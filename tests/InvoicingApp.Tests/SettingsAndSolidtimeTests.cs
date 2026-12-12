using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

public class SettingsViewModelTests
{
    private static (SettingsViewModel Vm, FakeSettingsRepository Repo, FakeSolidtimeConnector Connector) Create()
    {
        var repo = new FakeSettingsRepository();
        var connector = new FakeSolidtimeConnector();
        var config = new DatabaseConfig(SqliteDatabaseTests.TempDbPath().Replace(".db", "-config.json"));
        return (new SettingsViewModel(repo, connector, databasePath: "test.db", config), repo, connector);
    }

    [Fact]
    public void SwitchDatabase_SavesPointer()
    {
        var repo = new FakeSettingsRepository();
        var connector = new FakeSolidtimeConnector();
        var config = new DatabaseConfig(SqliteDatabaseTests.TempDbPath().Replace(".db", "-config.json"));
        var vm = new SettingsViewModel(repo, connector, databasePath: "test.db", config);
        var newPath = SqliteDatabaseTests.TempDbPath();

        vm.SwitchDatabase(newPath);

        Assert.Equal(newPath, config.Load());
        Assert.Contains(Path.GetFileName(newPath), vm.StatusMessage);
    }

    [Fact]
    public async Task Save_RoundTripsApiSettingsAndTestsApiConnection()
    {
        var (vm, repo, connector) = Create();
        vm.UseApi = true;
        vm.ApiEndpoint = "https://app.solidtime.io/";
        vm.UseOAuth = true;
        vm.ApiToken = "personal";
        vm.OAuthClientId = "client-9";
        vm.OAuthOrganizationId = "org-1";

        await vm.TestConnectionCommand.ExecuteAsync(null);

        var stored = repo.Get();
        Assert.Equal("api", stored.SolidtimeConnectionType);
        Assert.Equal("https://app.solidtime.io/", stored.SolidtimeApiEndpoint);
        Assert.Equal("oauth", stored.SolidtimeAuthMode);
        Assert.Equal("personal", stored.SolidtimeApiToken);
        Assert.Equal("client-9", stored.SolidtimeOAuthClientId);
        Assert.Equal("org-1", stored.SolidtimeApiOrganizationId);
        // The connector was consulted in API mode with the API fields, not the DB fields.
        Assert.Equal(SolidtimeConnectionMode.Api, connector.LastTested!.ConnectionMode);
        Assert.Equal(SolidtimeAuthMode.OAuth, connector.LastTested.AuthMode);
        Assert.Equal("org-1", connector.LastTested.ApiOrganizationId);
        Assert.Equal("Connection succeeded.", vm.StatusMessage);
    }

    [Fact]
    public void Save_ApiModeWithoutEndpoint_Refused()
    {
        var (vm, repo, _) = Create();
        vm.UseApi = true;
        vm.ApiEndpoint = " ";

        vm.SaveCommand.Execute(null);

        Assert.Contains("API endpoint", vm.StatusMessage);
        Assert.Equal("db", repo.Get().SolidtimeConnectionType); // nothing saved
    }

    [Fact]
    public async Task TestConnection_TokenMode_DiscoversAndSavesOrganization()
    {
        // Token mode needs an organization id but the user never types one:
        // Test Connection lists the token's organizations and auto-picks a single one.
        var memberships = new SolidtimeOAuthService(new FakeHttpHandler(_ => FakeHttpHandler.Json(
            System.Net.HttpStatusCode.OK,
            """{"data":[{"organization":{"id":"org-7","name":"Acme Org"}}]}""")));
        var repo = new FakeSettingsRepository();
        var config = new DatabaseConfig(SqliteDatabaseTests.TempDbPath().Replace(".db", "-config.json"));
        var vm = new SettingsViewModel(repo, new FakeSolidtimeConnector(), databasePath: "test.db", config, memberships);
        vm.UseApi = true;
        vm.ApiEndpoint = "https://app.solidtime.io";
        vm.ApiToken = "tok";

        await vm.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal("Connection succeeded.", vm.StatusMessage);
        var organization = Assert.Single(vm.Organizations);
        Assert.Equal("Acme Org", organization.Name);
        Assert.Equal("org-7", vm.SelectedOrganization?.Id);
        Assert.Equal("org-7", repo.Get().SolidtimeApiOrganizationId); // auto-selected and persisted
    }

    [Fact]
    public void Save_RoundTripsSolidtimeSettings()
    {
        var (vm, repo, _) = Create();
        vm.Host = "solidtime.local";
        vm.Port = "5433";
        vm.Database = "solidtime";
        vm.User = "app";
        vm.Password = "secret";
        vm.Script = "SELECT 1 AS project";

        vm.SaveCommand.Execute(null);

        var stored = repo.Get();
        Assert.Equal("solidtime.local", stored.SolidtimeHost);
        Assert.Equal(5433, stored.SolidtimePort);
        Assert.Equal("secret", stored.SolidtimePassword);
        Assert.Equal("SELECT 1 AS project", stored.SolidtimeScript);
        Assert.Equal("Settings saved.", vm.StatusMessage);
    }

    [Fact]
    public void Save_InvalidPort_Refused()
    {
        var (vm, repo, _) = Create();
        vm.Port = "not-a-port";
        vm.SaveCommand.Execute(null);
        Assert.Equal(5432, repo.Get().SolidtimePort);
        Assert.Contains("Port", vm.StatusMessage);
    }

    [Fact]
    public void Ctor_BlankScript_UsesDefault()
    {
        var (vm, repo, _) = Create();
        Assert.Equal(SolidtimeDefaults.Script, vm.Script);
    }

    [Fact]
    public async Task TestConnection_Failure_ReportedCleanly()
    {
        var (vm, _, connector) = Create();
        connector.TestError = "password authentication failed";
        vm.Host = "h"; vm.Database = "d"; vm.User = "u"; vm.Password = "wrong";

        await vm.TestConnectionCommand.ExecuteAsync(null);

        Assert.Contains("password authentication failed", vm.StatusMessage);
        Assert.StartsWith("Connection failed:", vm.StatusMessage);
    }

    [Fact]
    public async Task TestConnection_Success_PersistsSettingsFirst()
    {
        var (vm, repo, connector) = Create();
        vm.Host = "h"; vm.Database = "d"; vm.User = "u";

        await vm.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal("Connection succeeded.", vm.StatusMessage);
        Assert.Equal("h", repo.Get().SolidtimeHost);
        Assert.Equal("h", connector.LastTested!.Host);
        Assert.Equal(SolidtimeDefaults.Script, connector.LastTested.Script);
    }
}

public class SolidtimePickerViewModelTests
{
    private static SolidtimeEntry Entry(string description, decimal hours, decimal? rate) =>
        new("Website", "Nov 03", hours, description, "01:30", rate);

    private static SolidtimePickerViewModel Create(FakeSolidtimeConnector connector) =>
        new(connector, new SolidtimeSettings("h", 5432, "d", "u", "p", "SELECT 1"), customerRate: 90m);

    [Fact]
    public async Task Load_ListsAllReturnedEntries()
    {
        var connector = new FakeSolidtimeConnector();
        connector.ScriptResult = Enumerable.Range(0, 12)
            .Select(i => Entry($"task {i}", 1.5m, 85m)).ToList();
        var vm = Create(connector);
        await vm.LoadAsync();

        Assert.Equal(12, vm.Entries.Count);
        Assert.Contains("12", vm.StatusMessage);
    }

    [Fact]
    public async Task Load_QueryError_NoEntriesAddedAndErrorShown()
    {
        var connector = new FakeSolidtimeConnector
        {
            ScriptError = new System.InvalidOperationException("relation does not exist"),
        };
        var vm = Create(connector);
        await vm.LoadAsync();

        Assert.Empty(vm.Entries);
        Assert.Contains("relation does not exist", vm.StatusMessage);
    }

    [Fact]
    public async Task BuildSelectedLines_SingleSummaryLineFromEntries()
    {
        var connector = new FakeSolidtimeConnector();
        connector.ScriptResult =
        [
            Entry("Feature A", 4m, 85m),
            Entry("Feature B", 7.5m, 85m),
            Entry("Feature C", 0m, null),  // unrated entry falls back to customer rate
            Entry("Feature D", 1m, 85m),   // not selected
        ];
        var vm = Create(connector);
        await vm.LoadAsync();
        vm.Entries[0].IsSelected = true;
        vm.Entries[1].IsSelected = true;
        vm.Entries[2].IsSelected = true;

        var lines = vm.BuildSelectedLines();

        // Summary line + one child per selected entry; children roll into the summary.
        Assert.Equal(4, lines.Count);
        var summary = lines[0];
        Assert.Equal("Website", summary.Description);   // single shared project name
        Assert.Equal(0, summary.Level);
        Assert.Equal(11.5m, summary.DisplayQuantity);  // sum of hours
        Assert.Equal(85m, summary.DisplayUnitPrice);   // blended: (4+7.5)×85 / 11.5
        Assert.Equal(
        [
            ("Feature A", 4m, 85m),
            ("Feature B", 7.5m, 85m),
            ("Feature C", 0m, 90m),      // unrated entry falls back to customer rate
        ], lines.Skip(1).Select(l => (l.Description, l.Quantity, l.UnitPrice)));
        Assert.All(lines.Skip(1), l => Assert.Equal(new DateOnly(DateTime.Today.Year, 11, 3), l.Date));
        Assert.All(lines.Skip(1), l => Assert.Equal(1, l.Level));
    }

    [Fact]
    public async Task BuildSelectedLines_NoSelection_ReturnsEmpty()
    {
        var connector = new FakeSolidtimeConnector();
        connector.ScriptResult = [Entry("Feature A", 4m, 85m)];
        var vm = Create(connector);
        await vm.LoadAsync();

        Assert.Empty(vm.BuildSelectedLines());
    }

    [Fact]
    public async Task BuildSelectedLines_MixedProjects_SplitsIntoOneSummaryPerProject()
    {
        var connector = new FakeSolidtimeConnector();
        connector.ScriptResult =
        [
            new SolidtimeEntry("Website", "Nov 03", 2m, "A", "01:30", 60m),
            new SolidtimeEntry("Mobile app", "Nov 04", 3m, "B", "02:00", 60m),
        ];
        var vm = Create(connector);
        await vm.LoadAsync();
        vm.Entries[0].IsSelected = true;
        vm.Entries[1].IsSelected = true;

        var lines = vm.BuildSelectedLines();
        Assert.Equal(new[] { "Website", "Mobile app" }, lines.Where(l => l.Level == 0).Select(l => l.Description));
        Assert.Equal(2m, lines[0].DisplayQuantity);
        Assert.Equal(3m, lines[2].DisplayQuantity);
        Assert.Equal(60m, lines[0].DisplayUnitPrice);
    }
}
