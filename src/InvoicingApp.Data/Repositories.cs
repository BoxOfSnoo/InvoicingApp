using System.Data;
using System.Globalization;
using Dapper;
using InvoicingApp.Core;

namespace InvoicingApp.Data;

public sealed class SqliteBusinessProfileRepository(SqliteDatabase db) : IBusinessProfileRepository
{
    private sealed record ProfileRow(string Name, string Address, string Email, string Phone, string PaymentTermsList);

    public BusinessProfile Get()
    {
        using var connection = db.Open();
        var row = connection.QuerySingle<ProfileRow>(
            "SELECT name AS Name, address AS Address, email AS Email, phone AS Phone, payment_terms_list AS PaymentTermsList FROM business_profile WHERE id = 1");
        return new BusinessProfile
        {
            Name = row.Name,
            Address = row.Address,
            Email = row.Email,
            Phone = row.Phone,
            PaymentTermsList = row.PaymentTermsList.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList(),
        };
    }

    public void Save(BusinessProfile profile)
    {
        using var connection = db.Open();
        connection.Execute(
            "UPDATE business_profile SET name = $name, address = $address, email = $email, phone = $phone, payment_terms_list = $terms WHERE id = 1",
            new { name = profile.Name, address = profile.Address, email = profile.Email, phone = profile.Phone, terms = string.Join(",", profile.PaymentTermsList) });
    }
}

public sealed class SqliteTaxRepository(SqliteDatabase db) : ITaxRepository
{
    private sealed record TaxRow(long Id, string Name, string Rate, string Registration, string Provinces, string RegistrationLabel, long AlwaysShow);

    public IReadOnlyList<TaxDefinition> GetAll()
    {
        using var connection = db.Open();
        return connection.Query<TaxRow>("SELECT id AS Id, name AS Name, rate AS Rate, registration AS Registration, provinces AS Provinces, registration_label AS RegistrationLabel, always_show AS AlwaysShow FROM taxes ORDER BY name")
            .Select(r => new TaxDefinition { Id = (int)r.Id, Name = r.Name, Rate = Money.Parse(r.Rate), Registration = r.Registration, Provinces = r.Provinces, RegistrationLabel = r.RegistrationLabel, AlwaysShowOnInvoice = r.AlwaysShow != 0 })
            .ToList();
    }

    public void Add(TaxDefinition tax)
    {
        using var connection = db.Open();
        tax.Id = (int)connection.ExecuteScalar<long>(
            "INSERT INTO taxes (name, rate, registration, provinces, registration_label, always_show) VALUES ($name, $rate, $registration, $provinces, $label, $alwaysShow) RETURNING id",
            new { name = tax.Name, rate = tax.Rate, registration = tax.Registration, provinces = tax.Provinces, label = tax.RegistrationLabel, alwaysShow = tax.AlwaysShowOnInvoice ? 1 : 0 });
    }

    public void Update(TaxDefinition tax)
    {
        using var connection = db.Open();
        connection.Execute(
            "UPDATE taxes SET name = $name, rate = $rate, registration = $registration, provinces = $provinces, registration_label = $label, always_show = $alwaysShow WHERE id = $id",
            new { id = tax.Id, name = tax.Name, rate = tax.Rate, registration = tax.Registration, provinces = tax.Provinces, label = tax.RegistrationLabel, alwaysShow = tax.AlwaysShowOnInvoice ? 1 : 0 });
    }

    public bool IsReferenced(int id)
    {
        using var connection = db.Open();
        var tax = connection.QuerySingle<TaxRow>("SELECT id AS Id, name AS Name, rate AS Rate, registration AS Registration, provinces AS Provinces, registration_label AS RegistrationLabel, always_show AS AlwaysShow FROM taxes WHERE id = $id", new { id });
        // Invoice snapshots have no tax id; they are matched by the name and rate they were taken with.
        return connection.ExecuteScalar<long>(
            """
            SELECT EXISTS(SELECT 1 FROM customer_taxes WHERE tax_id = $id)
            OR EXISTS(SELECT 1 FROM invoice_taxes WHERE name = $name AND rate = $rate)
            """,
            new { id, name = tax.Name, rate = tax.Rate }) != 0;
    }

    public void Delete(int id)
    {
        if (IsReferenced(id))
            throw new InvalidOperationException("Tax is referenced by a customer or a finalized invoice and cannot be deleted.");
        using var connection = db.Open();
        connection.Execute("DELETE FROM taxes WHERE id = $id", new { id });
    }
}

public sealed class SqliteCustomerRepository(SqliteDatabase db) : ICustomerRepository
{
    // Decimals are stored as TEXT; Dapper constructor mapping needs the raw reader types.
    private sealed record CustomerRow(long Id, string Name, string Address, string Email, string HourlyRate, string PaymentTerms, string Province, long IsActive, long RoundingIncrement, long RoundingDirection);

    private const string Select = """
        SELECT id AS Id, name AS Name, address AS Address, email AS Email,
               hourly_rate AS HourlyRate, payment_terms AS PaymentTerms, province AS Province, is_active AS IsActive,
               rounding_increment AS RoundingIncrement, rounding_direction AS RoundingDirection
        FROM customers
        """;

    public IReadOnlyList<Customer> GetAll(bool activeOnly = false)
    {
        using var connection = db.Open();
        var customers = connection.Query<CustomerRow>(
            Select + (activeOnly ? " WHERE is_active = 1" : "") + " ORDER BY name").Select(ToCustomer).ToList();
        LoadTaxIds(connection, customers);
        return customers;
    }

    public Customer? Get(int id)
    {
        using var connection = db.Open();
        var row = connection.QuerySingleOrDefault<CustomerRow>(Select + " WHERE id = $id", new { id });
        if (row is null) return null;
        var customer = ToCustomer(row);
        LoadTaxIds(connection, [customer]);
        return customer;
    }

    public void Add(Customer customer)
    {
        using var connection = db.Open();
        using var transaction = connection.BeginTransaction();
        customer.Id = (int)connection.ExecuteScalar<long>(
            """
            INSERT INTO customers (name, address, email, hourly_rate, payment_terms, province, is_active,
                                   rounding_increment, rounding_direction)
            VALUES ($name, $address, $email, $rate, $terms, $province, $active, $roundingIncrement, $roundingDirection)
            RETURNING id
            """,
            CustomerParams(customer), transaction);
        InsertTaxIds(connection, transaction, customer);
        transaction.Commit();
    }

    public void Update(Customer customer)
    {
        using var connection = db.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            UPDATE customers SET name = $name, address = $address, email = $email, hourly_rate = $rate,
                   payment_terms = $terms, province = $province, is_active = $active,
                   rounding_increment = $roundingIncrement, rounding_direction = $roundingDirection
            WHERE id = $id
            """,
            CustomerParams(customer), transaction);
        connection.Execute("DELETE FROM customer_taxes WHERE customer_id = $id", new { id = customer.Id }, transaction);
        InsertTaxIds(connection, transaction, customer);
        transaction.Commit();
    }

    public bool IsReferenced(int id)
    {
        using var connection = db.Open();
        return connection.ExecuteScalar<long>("SELECT EXISTS(SELECT 1 FROM invoices WHERE customer_id = $id)", new { id }) != 0;
    }

    public void Delete(int id)
    {
        if (IsReferenced(id))
            throw new InvalidOperationException("Customer is referenced by one or more invoices and cannot be deleted. Deactivate it instead.");
        using var connection = db.Open();
        connection.Execute("DELETE FROM customers WHERE id = $id", new { id });
    }

    private static object CustomerParams(Customer customer) => new
    {
        id = customer.Id,
        name = customer.Name,
        address = customer.Address,
        email = customer.Email,
        rate = customer.HourlyRate,
        terms = customer.PaymentTerms,
        province = customer.Province,
        active = customer.IsActive ? 1 : 0,
        roundingIncrement = customer.RoundingIncrementMinutes,
        roundingDirection = (int)customer.RoundingDirection,
    };

    private static void InsertTaxIds(IDbConnection connection, IDbTransaction transaction, Customer customer)
    {
        foreach (var taxId in customer.TaxIds)
            connection.Execute("INSERT INTO customer_taxes (customer_id, tax_id) VALUES ($customerId, $taxId)",
                new { customerId = customer.Id, taxId }, transaction);
    }

    private static void LoadTaxIds(IDbConnection connection, IReadOnlyList<Customer> customers)
    {
        if (customers.Count == 0) return;
        var ids = customers.Select(c => (long)c.Id).ToList();
        var pairs = connection.Query<(long CustomerId, long TaxId)>(
            "SELECT customer_id AS CustomerId, tax_id AS TaxId FROM customer_taxes WHERE customer_id IN $ids", new { ids });
        foreach (var (customerId, taxId) in pairs)
            customers.Single(c => c.Id == (int)customerId).TaxIds.Add((int)taxId);
    }

    private static Customer ToCustomer(CustomerRow row) => new()
    {
        Id = (int)row.Id,
        Name = row.Name,
        Address = row.Address,
        Email = row.Email,
        HourlyRate = Money.Parse(row.HourlyRate),
        PaymentTerms = row.PaymentTerms,
        Province = row.Province,
        IsActive = row.IsActive != 0,
        RoundingIncrementMinutes = (int)row.RoundingIncrement,
        RoundingDirection = (RoundingDirection)(int)row.RoundingDirection,
    };
}

public sealed class SqliteInvoiceRepository(SqliteDatabase db) : IInvoiceRepository
{
    private sealed record InvoiceRow(long Id, long CustomerId, string InvoiceDate, string Notes, string Status, string? Number, string? PaymentDate);
    private sealed record LineRow(long InvoiceId, long Id, string Description, string Quantity, string UnitPrice, long Level, string Kind, string? Date, string Ref, string? SolidtimeEntryId);
    private sealed record InvoiceTaxRow(long InvoiceId, long Position, string Name, string Rate, string Registration);
    private sealed record HistoryRow(long Id, long InvoiceId, string Number, string Tags, string RetiredAt);

    private const string Select = """
        SELECT id AS Id, customer_id AS CustomerId, invoice_date AS InvoiceDate, notes AS Notes,
               status AS Status, number AS Number, payment_date AS PaymentDate
        FROM invoices
        """;

    public IReadOnlyList<Invoice> GetAll()
    {
        using var connection = db.Open();
        var invoices = connection.Query<InvoiceRow>(Select + " ORDER BY id").Select(ToInvoice).ToList();
        foreach (var lines in connection.Query<LineRow>(
                     "SELECT invoice_id AS InvoiceId, id AS Id, description AS Description, quantity AS Quantity, unit_price AS UnitPrice, level AS Level, kind AS Kind, date AS Date, ref AS Ref, solidtime_entry_id AS SolidtimeEntryId FROM invoice_lines ORDER BY id")
                     .GroupBy(r => r.InvoiceId))
            invoices.Single(i => i.Id == (int)lines.Key).Lines = lines.Select(ToLine).ToList();
        LoadTaxes(connection, invoices);
        return invoices;
    }

    public Invoice? Get(int id)
    {
        using var connection = db.Open();
        var row = connection.QuerySingleOrDefault<InvoiceRow>(Select + " WHERE id = $id", new { id });
        if (row is null) return null;
        var invoice = ToInvoice(row);
        LoadLines(connection, invoice);
        LoadTaxes(connection, [invoice]);
        return invoice;
    }

    public void Add(Invoice invoice)
    {
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only draft invoices can be created.");
        using var connection = db.Open();
        using var transaction = connection.BeginTransaction();
        invoice.Id = (int)connection.ExecuteScalar<long>(
            """
            INSERT INTO invoices (customer_id, invoice_date, notes, number, status)
            VALUES ($customerId, $date, $notes, $number, 'draft') RETURNING id
            """,
            HeaderParams(invoice), transaction);
        foreach (var line in invoice.Lines)
            InsertLine(connection, transaction, invoice.Id, line);
        transaction.Commit();
    }

    public void Update(Invoice invoice)
    {
        using var connection = db.Open();
        RequireDraftInDb(connection, invoice.Id);
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            "UPDATE invoices SET customer_id = $customerId, invoice_date = $date, notes = $notes, number = $number WHERE id = $id",
            HeaderParams(invoice), transaction);
        connection.Execute("DELETE FROM invoice_lines WHERE invoice_id = $id", new { id = invoice.Id }, transaction);
        foreach (var line in invoice.Lines)
            InsertLine(connection, transaction, invoice.Id, line);
        transaction.Commit();
    }

    public void Delete(int id)
    {
        using var connection = db.Open();
        RequireDraftInDb(connection, id);
        connection.Execute("DELETE FROM invoices WHERE id = $id", new { id });
    }

    public string Finalize(int id)
    {
        using var connection = db.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            var invoice = connection.QuerySingleOrDefault<(long CustomerId, string Status, string? Number)?>(
                "SELECT customer_id AS CustomerId, status AS Status, number AS Number FROM invoices WHERE id = $id", new { id }, transaction);
            if (invoice is null) throw new InvalidOperationException("Invoice not found.");
            if (invoice.Value.Status != "draft") throw new InvalidOperationException("Only draft invoices can be finalized.");

            var taxes = connection.Query<(long Id, string Name, string Rate, string Registration)>(
                """
                SELECT t.id AS Id, t.name AS Name, t.rate AS Rate, t.registration AS Registration
                FROM customer_taxes ct JOIN taxes t ON t.id = ct.tax_id
                WHERE ct.customer_id = $customerId ORDER BY t.id
                """,
                new { customerId = invoice.Value.CustomerId }, transaction).ToList();

            // A preset draft number does not consume the counter. Numbers are stored as bare
            // digits; the "Invoice" prefix is display-only (PDF themes, export filenames).
            var preset = string.IsNullOrWhiteSpace(invoice.Value.Number) ? null : invoice.Value.Number.Trim();
            var next = preset is null ? connection.QuerySingle<long>("SELECT next_invoice_number FROM settings WHERE id = 1", transaction: transaction) : 0;
            var number = (preset ?? next.ToString()).PadLeft(5, '0');
            // The draft's own row carries its preset number, so exclude it from the collision check.
            var collision = connection.ExecuteScalar<long>(
                "SELECT EXISTS(SELECT 1 FROM invoices WHERE number = $number AND id <> $id)", new { id, number }, transaction) != 0;
            if (collision)
                throw new InvalidOperationException(preset is null
                    ? $"Invoice number {number} is already used by a stored invoice. Adjust the next-number setting."
                    : $"Invoice number {number} is already used by a stored invoice. Clear or change the invoice number.");

            connection.Execute(
                "UPDATE invoices SET status = 'finalized', number = $number WHERE id = $id", new { id, number }, transaction);
            var position = 1;
            foreach (var tax in taxes)
                connection.Execute(
                    "INSERT INTO invoice_taxes (invoice_id, position, name, rate, registration) VALUES ($invoiceId, $position, $name, $rate, $registration)",
                    new { invoiceId = id, position = position++, name = tax.Name, rate = tax.Rate, registration = tax.Registration }, transaction);
            if (preset is null)
                connection.Execute("UPDATE settings SET next_invoice_number = $next WHERE id = 1", new { next = next + 1 }, transaction);
            transaction.Commit();
            return number;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public void MarkPaid(int id, DateOnly paymentDate)
    {
        using var connection = db.Open();
        var status = connection.ExecuteScalar<string?>("SELECT status FROM invoices WHERE id = $id", new { id })
            ?? throw new InvalidOperationException("Invoice not found.");
        if (status != "finalized") throw new InvalidOperationException("Only finalized invoices can be marked paid.");
        connection.Execute("UPDATE invoices SET status = 'paid', payment_date = $date WHERE id = $id",
            new { id, date = paymentDate.ToString("yyyy-MM-dd") });
    }

    /// <summary>Reverse of Finalize: back to draft, number retired into invoice history, tax snapshot dropped.</summary>
    public void Reopen(int id)
    {
        using var connection = db.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            var status = connection.ExecuteScalar<string?>("SELECT status FROM invoices WHERE id = $id", new { id }, transaction)
                ?? throw new InvalidOperationException("Invoice not found.");
            if (status != "finalized") throw new InvalidOperationException("Only finalized invoices can be reopened.");
            var (number, invoiceDate) = connection.QuerySingle<(string Number, string InvoiceDate)>(
                "SELECT number AS Number, invoice_date AS InvoiceDate FROM invoices WHERE id = $id AND status = 'finalized'", new { id }, transaction);
            // shortcut: tag rule mirrors InvoiceListViewModel.TagSolidtimeEntriesAsync; keep both in sync.
            // Tags only make sense for invoices that reference solidtime entries; otherwise store none.
            var hasSolidtime = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM invoice_lines WHERE invoice_id = $id AND solidtime_entry_id IS NOT NULL AND solidtime_entry_id <> ''",
                new { id }, transaction) > 0;
            var tags = hasSolidtime ? $"invoiced,{number},{DateOnly.Parse(invoiceDate, CultureInfo.InvariantCulture).Year}" : "";
            connection.Execute(
                "INSERT INTO invoice_history (invoice_id, number, tags, retired_at) VALUES ($invoiceId, $number, $tags, $retiredAt)",
                new
                {
                    invoiceId = id,
                    number,
                    tags,
                    retiredAt = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                }, transaction);
            connection.Execute("UPDATE invoices SET status = 'draft', number = NULL WHERE id = $id", new { id }, transaction);
            connection.Execute("DELETE FROM invoice_taxes WHERE invoice_id = $id", new { id }, transaction);
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public IReadOnlyList<InvoiceHistoryEntry> GetHistory(int invoiceId)
    {
        using var connection = db.Open();
        return connection.Query<HistoryRow>(
                "SELECT id AS Id, invoice_id AS InvoiceId, number AS Number, tags AS Tags, retired_at AS RetiredAt FROM invoice_history WHERE invoice_id = $invoiceId ORDER BY id",
                new { invoiceId })
            .Select(r => new InvoiceHistoryEntry
            {
                Id = (int)r.Id,
                InvoiceId = (int)r.InvoiceId,
                Number = r.Number,
                Tags = r.Tags,
                RetiredAt = DateOnly.Parse(r.RetiredAt, CultureInfo.InvariantCulture),
            })
            .ToList();
    }

    /// <summary>Bare five-digit digits — the number a blank draft's finalization would assign next.</summary>
    public string SuggestedInvoiceNumber()
    {
        using var connection = db.Open();
        var next = connection.QuerySingle<long>("SELECT next_invoice_number FROM settings WHERE id = 1");
        return $"{next:00000}";
    }

    private static object HeaderParams(Invoice invoice) => new
    {
        id = invoice.Id,
        customerId = invoice.CustomerId,
        date = invoice.InvoiceDate.ToString("yyyy-MM-dd"),
        notes = invoice.Notes,
        number = invoice.Number,
    };

    private static void InsertLine(IDbConnection connection, IDbTransaction transaction, int invoiceId, InvoiceLine line)
    {
        line.InvoiceId = invoiceId;
        line.Id = (int)connection.ExecuteScalar<long>(
            "INSERT INTO invoice_lines (invoice_id, description, quantity, unit_price, level, kind, date, ref, solidtime_entry_id) VALUES ($invoiceId, $description, $quantity, $unitPrice, $level, $kind, $date, $ref, $solidtimeEntryId) RETURNING id",
            new { invoiceId, description = line.Description, quantity = line.Quantity, unitPrice = line.UnitPrice, level = line.Level, kind = KindToString(line.Kind), date = line.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), @ref = line.Ref, solidtimeEntryId = line.SolidtimeEntryId }, transaction);
    }

    private static void LoadLines(IDbConnection connection, Invoice invoice) =>
        invoice.Lines = connection.Query<LineRow>(
            "SELECT invoice_id AS InvoiceId, id AS Id, description AS Description, quantity AS Quantity, unit_price AS UnitPrice, level AS Level, kind AS Kind, date AS Date, ref AS Ref, solidtime_entry_id AS SolidtimeEntryId FROM invoice_lines WHERE invoice_id = $invoiceId ORDER BY id",
            new { invoiceId = invoice.Id })
            .Select(ToLine)
            .ToList();

    private static void LoadTaxes(IDbConnection connection, IReadOnlyList<Invoice> invoices)
    {
        if (invoices.Count == 0) return;
        var ids = invoices.Select(i => (long)i.Id).ToList();
        var rows = connection.Query<InvoiceTaxRow>(
            "SELECT invoice_id AS InvoiceId, position AS Position, name AS Name, rate AS Rate, registration AS Registration FROM invoice_taxes WHERE invoice_id IN $ids ORDER BY position",
            new { ids });
        foreach (var row in rows)
            invoices.Single(i => i.Id == (int)row.InvoiceId).Taxes.Add(new InvoiceTax
            {
                Name = row.Name,
                Rate = Money.Parse(row.Rate),
                Registration = row.Registration,
            });
    }

    private static InvoiceLine ToLine(LineRow r) => new()
    {
        Id = (int)r.Id,
        InvoiceId = (int)r.InvoiceId,
        Description = r.Description,
        Quantity = Money.Parse(r.Quantity),
        UnitPrice = Money.Parse(r.UnitPrice),
        Level = (int)r.Level,
        Kind = r.Kind switch
        {
            "note" => LineKind.Note,
            "subtotal" => LineKind.Subtotal,
            _ => LineKind.Normal,
        },
        Date = r.Date is null ? null : DateOnly.Parse(r.Date, CultureInfo.InvariantCulture),
        Ref = r.Ref,
        SolidtimeEntryId = r.SolidtimeEntryId,
    };

    private static string KindToString(LineKind kind) => kind switch
    {
        LineKind.Note => "note",
        LineKind.Subtotal => "subtotal",
        _ => "normal",
    };

    private static Invoice ToInvoice(InvoiceRow row) => new()
    {
        Id = (int)row.Id,
        CustomerId = (int)row.CustomerId,
        InvoiceDate = DateOnly.Parse(row.InvoiceDate, CultureInfo.InvariantCulture),
        Notes = row.Notes,
        Status = Enum.Parse<InvoiceStatus>(row.Status, ignoreCase: true),
        Number = row.Number,
        PaymentDate = row.PaymentDate is null ? null : DateOnly.Parse(row.PaymentDate, CultureInfo.InvariantCulture),
    };

    private static void RequireDraftInDb(IDbConnection connection, int id)
    {
        var status = connection.ExecuteScalar<string?>("SELECT status FROM invoices WHERE id = $id", new { id })
            ?? throw new InvalidOperationException("Invoice not found.");
        if (status != "draft")
            throw new InvalidOperationException("Only draft invoices can be edited or deleted.");
    }
}

public sealed class SqliteSettingsRepository(SqliteDatabase db) : ISettingsRepository
{
    private sealed record SettingsRow(
        long NextInvoiceNumber, string SolidtimeHost, long SolidtimePort, string SolidtimeDatabase,
        string SolidtimeUser, string SolidtimePassword, string SolidtimeScript, string InvoiceTheme, string AppTheme,
        string SolidtimeConnectionType, string SolidtimeApiEndpoint, string SolidtimeAuthMode, string SolidtimeApiToken,
        string SolidtimeOAuthClientId, string SolidtimeOAuthAccessToken, string SolidtimeOAuthRefreshToken,
        string? SolidtimeOAuthExpiresAt, string SolidtimeApiOrganizationId);

    public AppSettings Get()
    {
        using var connection = db.Open();
        var row = connection.QuerySingle<SettingsRow>(
            """
            SELECT next_invoice_number AS NextInvoiceNumber, solidtime_host AS SolidtimeHost, solidtime_port AS SolidtimePort,
                   solidtime_database AS SolidtimeDatabase, solidtime_user AS SolidtimeUser,
                   solidtime_password AS SolidtimePassword, solidtime_script AS SolidtimeScript,
                   invoice_theme AS InvoiceTheme, app_theme AS AppTheme,
                   solidtime_connection_type AS SolidtimeConnectionType, solidtime_api_endpoint AS SolidtimeApiEndpoint,
                   solidtime_auth_mode AS SolidtimeAuthMode, solidtime_api_token AS SolidtimeApiToken,
                   solidtime_oauth_client_id AS SolidtimeOAuthClientId, solidtime_oauth_access_token AS SolidtimeOAuthAccessToken,
                   solidtime_oauth_refresh_token AS SolidtimeOAuthRefreshToken, solidtime_oauth_expires_at AS SolidtimeOAuthExpiresAt,
                   solidtime_api_organization_id AS SolidtimeApiOrganizationId
            FROM settings WHERE id = 1
            """);
        return new AppSettings
        {
            NextInvoiceNumber = (int)row.NextInvoiceNumber,
            SolidtimeHost = row.SolidtimeHost,
            SolidtimePort = (int)row.SolidtimePort,
            SolidtimeDatabase = row.SolidtimeDatabase,
            SolidtimeUser = row.SolidtimeUser,
            SolidtimePassword = row.SolidtimePassword,
            SolidtimeScript = row.SolidtimeScript,
            InvoiceTheme = row.InvoiceTheme,
            AppTheme = row.AppTheme,
            SolidtimeConnectionType = row.SolidtimeConnectionType,
            SolidtimeApiEndpoint = row.SolidtimeApiEndpoint,
            SolidtimeAuthMode = row.SolidtimeAuthMode,
            SolidtimeApiToken = row.SolidtimeApiToken,
            SolidtimeOAuthClientId = row.SolidtimeOAuthClientId,
            SolidtimeOAuthAccessToken = row.SolidtimeOAuthAccessToken,
            SolidtimeOAuthRefreshToken = row.SolidtimeOAuthRefreshToken,
            SolidtimeOAuthExpiresAt = row.SolidtimeOAuthExpiresAt is null
                ? default
                : DateTimeOffset.Parse(row.SolidtimeOAuthExpiresAt, CultureInfo.InvariantCulture),
            SolidtimeApiOrganizationId = row.SolidtimeApiOrganizationId,
        };
    }

    public void Save(AppSettings settings)
    {
        // next_invoice_number is deliberately NOT written here: the counter belongs to
        // invoice finalization only, so saving settings can never reset the numbering series.
        using var connection = db.Open();
        connection.Execute(
            """
            UPDATE settings SET solidtime_host = $host, solidtime_port = $port,
                   solidtime_database = $database, solidtime_user = $user, solidtime_password = $password,
                   solidtime_script = $script, invoice_theme = $theme, app_theme = $appTheme,
                   solidtime_connection_type = $connectionType, solidtime_api_endpoint = $apiEndpoint,
                   solidtime_auth_mode = $authMode, solidtime_api_token = $apiToken,
                   solidtime_oauth_client_id = $oauthClientId, solidtime_oauth_access_token = $oauthAccessToken,
                   solidtime_oauth_refresh_token = $oauthRefreshToken, solidtime_oauth_expires_at = $oauthExpiresAt,
                   solidtime_api_organization_id = $apiOrganizationId
            WHERE id = 1
            """,
            new
            {
                host = settings.SolidtimeHost, port = settings.SolidtimePort, database = settings.SolidtimeDatabase,
                user = settings.SolidtimeUser, password = settings.SolidtimePassword, script = settings.SolidtimeScript,
                theme = settings.InvoiceTheme, appTheme = settings.AppTheme,
                connectionType = settings.SolidtimeConnectionType, apiEndpoint = settings.SolidtimeApiEndpoint,
                authMode = settings.SolidtimeAuthMode, apiToken = settings.SolidtimeApiToken,
                oauthClientId = settings.SolidtimeOAuthClientId, oauthAccessToken = settings.SolidtimeOAuthAccessToken,
                oauthRefreshToken = settings.SolidtimeOAuthRefreshToken,
                oauthExpiresAt = settings.SolidtimeOAuthExpiresAt == default
                    ? null : settings.SolidtimeOAuthExpiresAt.ToString("o", CultureInfo.InvariantCulture),
                apiOrganizationId = settings.SolidtimeApiOrganizationId,
            });
    }

    public void SetNextInvoiceNumber(int value)
    {
        using var connection = db.Open();
        connection.Execute("UPDATE settings SET next_invoice_number = $next WHERE id = 1",
            new { next = value });
    }
}

/// <summary>Decimals are stored as TEXT; parse them back exactly.</summary>
internal static class Money
{
    public static decimal Parse(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
