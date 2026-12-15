using System;
using System.Collections.Generic;
using System.Linq;
using InvoicingApp.Core;

namespace InvoicingApp.Tests.Fakes;

public sealed class FakeInvoiceRepository : IInvoiceRepository
{
    private readonly FakeCustomerRepository _customers;
    private readonly ITaxRepository? _taxes;
    private readonly List<Invoice> _invoices = [];
    private readonly List<InvoiceHistoryEntry> _history = [];
    private int _nextId = 1;

    public Func<int, bool>? NumberCollision { get; set; }
    public int NextInvoiceNumber { get; set; } = 1;

    public FakeInvoiceRepository(FakeCustomerRepository customers, ITaxRepository? taxes = null)
    {
        _customers = customers;
        _taxes = taxes;
    }

    public IReadOnlyList<Invoice> GetAll() => _invoices.ToList();

    public Invoice? Get(int id)
    {
        var invoice = _invoices.FirstOrDefault(i => i.Id == id);
        if (invoice is null) return null;
        return invoice; // Lines are shared references; Get-with-lines semantics are trivial here.
    }

    public void Add(Invoice invoice)
    {
        invoice.Id = _nextId++;
        _invoices.Add(invoice);
    }

    public string SuggestedInvoiceNumber() => $"{NextInvoiceNumber:00000}";

    public void Update(Invoice invoice)
    {
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only draft invoices can be edited.");
        var existing = Get(invoice.Id) ?? throw new InvalidOperationException($"No invoice {invoice.Id}");
        existing.CustomerId = invoice.CustomerId;
        existing.InvoiceDate = invoice.InvoiceDate;
        existing.Notes = invoice.Notes;
        existing.Number = invoice.Number;
        existing.Lines = invoice.Lines;
    }

    public void Delete(int id)
    {
        var invoice = Get(id) ?? throw new InvalidOperationException($"No invoice {id}");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only draft invoices can be deleted.");
        _invoices.Remove(invoice);
        _history.RemoveAll(h => h.InvoiceId == id);
    }

    public string Finalize(int id)
    {
        var invoice = Get(id) ?? throw new InvalidOperationException($"No invoice {id}");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only draft invoices can be finalized.");
        // A preset draft number does not consume the counter; numbers are stored bare.
        var preset = invoice.Number;
        var number = (preset ?? NextInvoiceNumber.ToString()).PadLeft(5, '0');
        if (NumberCollision?.Invoke(invoice.Id) == true || _invoices.Any(i => i.Number == number && i.Id != invoice.Id))
            throw new InvalidOperationException($"Invoice number {number} already exists.");
        var customer = _customers.Get(invoice.CustomerId)
            ?? throw new InvalidOperationException($"No customer {invoice.CustomerId}");
        invoice.Status = InvoiceStatus.Finalized;
        invoice.Number = number;
        // Snapshot the customer's currently selected taxes (name/rate/registration).
        var definitions = _taxes?.GetAll() ?? [];
        invoice.Taxes = customer.TaxIds
            .Select(id => definitions.FirstOrDefault(d => d.Id == id))
            .Where(d => d is not null)
            .Select(d => new InvoiceTax { Name = d!.Name, Rate = d.Rate, Registration = d.Registration })
            .ToList();
        if (preset is null)
            NextInvoiceNumber++;
        return number;
    }

    public void MarkPaid(int id, DateOnly paymentDate)
    {
        var invoice = Get(id) ?? throw new InvalidOperationException($"No invoice {id}");
        if (invoice.Status != InvoiceStatus.Finalized)
            throw new InvalidOperationException("Only finalized invoices can be marked paid.");
        invoice.Status = InvoiceStatus.Paid;
        invoice.PaymentDate = paymentDate;
    }

    public void Reopen(int id)
    {
        var invoice = Get(id) ?? throw new InvalidOperationException($"No invoice {id}");
        if (invoice.Status != InvoiceStatus.Finalized)
            throw new InvalidOperationException("Only finalized invoices can be reopened.");
        var retired = invoice.Number;
        invoice.Status = InvoiceStatus.Draft;
        invoice.Number = null;
        invoice.Taxes = [];
        if (retired is not null)
            _history.Add(new InvoiceHistoryEntry
            {
                Id = _history.Count + 1,
                InvoiceId = id,
                Number = retired,
                // shortcut: tag rule mirrors InvoiceListViewModel.TagSolidtimeEntriesAsync; keep both in sync.
                // Tags only make sense for invoices that reference solidtime entries; otherwise store none.
                Tags = invoice.Lines.Any(l => !string.IsNullOrWhiteSpace(l.SolidtimeEntryId))
                    ? $"invoiced,{retired},{invoice.InvoiceDate.Year}"
                    : "",
                RetiredAt = DateOnly.FromDateTime(DateTime.Today),
            });
    }

    public IReadOnlyList<InvoiceHistoryEntry> GetHistory(int invoiceId) =>
        _history.Where(h => h.InvoiceId == invoiceId).ToList();
}
