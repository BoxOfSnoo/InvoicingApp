using InvoicingApp.Core;

namespace InvoicingApp.Data;

/// <summary>Forwards calls to the connector chosen by the connection mode, so callers keep a single ISolidtimeConnector.</summary>
public sealed class SolidtimeConnectorRouter(ISolidtimeConnector database, ISolidtimeConnector api) : ISolidtimeConnector
{
    public string? TestConnection(SolidtimeSettings settings) =>
        Route(settings).TestConnection(settings);

    public IReadOnlyList<SolidtimeEntry> RunScript(SolidtimeSettings settings) =>
        Route(settings).RunScript(settings);

    public void TagEntries(SolidtimeSettings settings, IReadOnlyList<string> entryIds, IReadOnlyList<string> tagNames) =>
        Route(settings).TagEntries(settings, entryIds, tagNames);

    private ISolidtimeConnector Route(SolidtimeSettings settings) =>
        settings.ConnectionMode == SolidtimeConnectionMode.Api ? api : database;
}
