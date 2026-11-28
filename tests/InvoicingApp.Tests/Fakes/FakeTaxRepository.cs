using System;
using System.Collections.Generic;
using System.Linq;
using InvoicingApp.Core;

namespace InvoicingApp.Tests.Fakes;

public sealed class FakeTaxRepository : ITaxRepository
{
    private readonly List<TaxDefinition> _taxes = [];
    private int _nextId = 1;

    /// <summary>Ids that simulate "referenced by a customer or invoice" for delete refusal.</summary>
    public HashSet<int> ReferencedIds { get; } = [];

    public IReadOnlyList<TaxDefinition> GetAll() => _taxes.ToList();

    public void Add(TaxDefinition tax)
    {
        tax.Id = _nextId++;
        _taxes.Add(tax);
    }

    public void Update(TaxDefinition tax)
    {
        var existing = _taxes.FirstOrDefault(t => t.Id == tax.Id)
            ?? throw new InvalidOperationException($"No tax {tax.Id}");
        _taxes.Remove(existing);
        _taxes.Add(tax);
    }

    public bool IsReferenced(int id) => ReferencedIds.Contains(id);

    public void Delete(int id)
    {
        if (IsReferenced(id))
            throw new InvalidOperationException("Tax is referenced by a customer or invoice.");
        var existing = _taxes.FirstOrDefault(t => t.Id == id)
            ?? throw new InvalidOperationException($"No tax {id}");
        _taxes.Remove(existing);
    }
}
