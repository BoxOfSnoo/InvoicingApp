using System;
using System.Collections.Generic;
using System.Linq;
using InvoicingApp.Core;

namespace InvoicingApp.Tests.Fakes;

public sealed class FakeCustomerRepository : ICustomerRepository
{
    private readonly List<Customer> _customers = [];
    private int _nextId = 1;

    /// <summary>Ids that simulate "referenced by an invoice" for delete refusal.</summary>
    public HashSet<int> ReferencedIds { get; } = [];

    public IReadOnlyList<Customer> GetAll(bool activeOnly = false) =>
        _customers.Where(c => !activeOnly || c.IsActive).ToList();

    public Customer? Get(int id) => _customers.FirstOrDefault(c => c.Id == id);

    public void Add(Customer customer)
    {
        customer.Id = _nextId++;
        _customers.Add(customer);
    }

    public void Update(Customer customer)
    {
        var existing = Get(customer.Id) ?? throw new InvalidOperationException($"No customer {customer.Id}");
        _customers.Remove(existing);
        _customers.Add(customer);
    }

    public bool IsReferenced(int id) => ReferencedIds.Contains(id);

    public void Delete(int id)
    {
        if (IsReferenced(id))
            throw new InvalidOperationException("Customer is referenced by an invoice.");
        var existing = Get(id) ?? throw new InvalidOperationException($"No customer {id}");
        _customers.Remove(existing);
    }
}
