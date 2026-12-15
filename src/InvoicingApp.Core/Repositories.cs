using System;
using System.Collections.Generic;

namespace InvoicingApp.Core;

public interface IBusinessProfileRepository
{
    BusinessProfile Get();
    void Save(BusinessProfile profile);
}

public interface ICustomerRepository
{
    IReadOnlyList<Customer> GetAll(bool activeOnly = false);
    Customer? Get(int id);
    void Add(Customer customer);
    void Update(Customer customer);
    bool IsReferenced(int id);
    /// <summary>Throws InvalidOperationException when the customer is referenced by any invoice.</summary>
    void Delete(int id);
}

public interface ITaxRepository
{
    IReadOnlyList<TaxDefinition> GetAll();
    /// <summary>Adds a tax definition; sets Id.</summary>
    void Add(TaxDefinition tax);
    void Update(TaxDefinition tax);
    /// <summary>True while any customer selects this tax, or any finalized invoice snapshot matches its name and rate.</summary>
    bool IsReferenced(int id);
    /// <summary>Throws InvalidOperationException when the tax is referenced.</summary>
    void Delete(int id);
}

public interface IInvoiceRepository
{
    IReadOnlyList<Invoice> GetAll();
    /// <summary>Invoice including its lines.</summary>
    Invoice? Get(int id);
    /// <summary>Adds a draft invoice with its lines; sets Id.</summary>
    void Add(Invoice invoice);
    /// <summary>Updates a draft invoice's header and replaces its lines. Throws when not draft.</summary>
    void Update(Invoice invoice);
    /// <summary>Deletes a draft invoice with its lines. Throws when not draft.</summary>
    void Delete(int id);
    /// <summary>Single transaction: snapshots the customer's selected taxes, assigns the next
    /// InvoiceNNNNN number and advances the counter. Returns the assigned number.</summary>
    string Finalize(int id);
    /// <summary>The number a blank draft's finalization would assign next, as bare digits
    /// (e.g. 00042; Finalize adds the Invoice prefix).</summary>
    string SuggestedInvoiceNumber();
    /// <summary>Throws when the invoice is not finalized.</summary>
    void MarkPaid(int id, DateOnly paymentDate);

    /// <summary>Reverse of Finalize: back to draft, number retired into the invoice's
    /// numbering history, tax snapshot dropped.</summary>
    void Reopen(int id);

    /// <summary>Numbers retired by reopening, oldest first.</summary>
    IReadOnlyList<InvoiceHistoryEntry> GetHistory(int invoiceId);
}

public interface ISettingsRepository
{
    AppSettings Get();
    void Save(AppSettings settings);

    /// <summary>Seeds the invoice numbering series counter. Collision with a stored number
    /// is still refused at finalization time.</summary>
    void SetNextInvoiceNumber(int value);
}

/// <summary>Platform-neutral credential storage (OS keychain/credential manager). Values never
/// touch the database; a failure to write must abort the save that triggered it.</summary>
public interface ISecretStore
{
    /// <summary>Returns the stored value, or null when the key is absent.</summary>
    string? Get(string key);

    /// <summary>Stores (creating or replacing) the value. Throws when the platform store fails.</summary>
    void Set(string key, string value);
}

/// <summary>One key per solidtime credential; each migrates and refreshes independently.</summary>
public static class SecretKeys
{
    public const string SolidtimeDbPassword = "InvoicingApp/solidtime-db-password";
    public const string SolidtimeApiToken = "InvoicingApp/solidtime-api-token";
    public const string SolidtimeOAuthAccess = "InvoicingApp/solidtime-oauth-access";
    public const string SolidtimeOAuthRefresh = "InvoicingApp/solidtime-oauth-refresh";
}
