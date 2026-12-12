using System.Collections.Generic;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using Xunit;

namespace InvoicingApp.Tests.Fakes;

public sealed class FakeSettingsRepository : ISettingsRepository
{
    public AppSettings Stored { get; set; } = new();

    public AppSettings Get() => Stored;

    public void Save(AppSettings settings) => Stored = settings;

    public void SetNextInvoiceNumber(int value) => Stored.NextInvoiceNumber = value;
}

public sealed class FakeSolidtimeConnector : ISolidtimeConnector
{
    public string? TestError { get; set; }
    public IReadOnlyList<SolidtimeEntry> ScriptResult { get; set; } = [];
    public System.Exception? ScriptError { get; set; }
    public SolidtimeSettings? LastTested { get; private set; }
    public SolidtimeSettings? LastScript { get; private set; }
    public System.Exception? TagError { get; set; }
    public List<(SolidtimeSettings Settings, IReadOnlyList<string> EntryIds, IReadOnlyList<string> TagNames)> TagCalls { get; } = [];

    public string? TestConnection(SolidtimeSettings settings)
    {
        LastTested = settings;
        return TestError;
    }

    public IReadOnlyList<SolidtimeEntry> RunScript(SolidtimeSettings settings)
    {
        LastScript = settings;
        if (ScriptError is not null) throw ScriptError;
        return ScriptResult;
    }

    public void TagEntries(SolidtimeSettings settings, IReadOnlyList<string> entryIds, IReadOnlyList<string> tagNames)
    {
        TagCalls.Add((settings, entryIds, tagNames));
        if (TagError is not null) throw TagError;
    }
}
