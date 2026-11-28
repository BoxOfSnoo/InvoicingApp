using InvoicingApp.Core;

namespace InvoicingApp.Tests;

public sealed class FakeBusinessProfileRepository : IBusinessProfileRepository
{
    public BusinessProfile Stored { get; set; } = new() { Name = "" };

    public BusinessProfile Get() => Stored;
    public void Save(BusinessProfile profile) => Stored = profile;
}
