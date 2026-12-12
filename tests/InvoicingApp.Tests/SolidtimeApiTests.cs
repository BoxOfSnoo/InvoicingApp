using System.Net;
using System.Text;
using InvoicingApp.Core;
using InvoicingApp.Data;
using Xunit;

namespace InvoicingApp.Tests;

internal sealed class FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    // The connector disposes each request (and its content) when the call returns; tests read
    // bodies afterwards, so capture them at send time.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<HttpRequestMessage, string> Bodies = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken) =>
        Task.FromResult(Send(request, cancellationToken));

    protected override HttpResponseMessage Send(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Bodies.TryAdd(request, request.Content?.ReadAsStringAsync(cancellationToken).Result ?? "");
        return respond(request);
    }

    public static string Body(HttpRequestMessage request) =>
        Bodies.TryGetValue(request, out var body)
            ? body
            : request.Content is null ? "" : request.Content.ReadAsStringAsync().Result;

    public static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };
}

public class SolidtimeApiConnectorTests
{
    private static readonly SolidtimeSettings ApiSettings = new("h", 5432, "d", "u", "p", "script")
    {
        ConnectionMode = SolidtimeConnectionMode.Api,
        ApiEndpoint = "https://solidtime.example",
        ApiToken = "token-1",
        ApiOrganizationId = "org-9",
    };

    private static HttpResponseMessage Projects(HttpStatusCode status = HttpStatusCode.OK) => FakeHttpHandler.Json(status,
        """{"data":[{"id":"p1","name":"Website","billable_rate":8500},{"id":"p2","name":"Mobile"}]}""");

    private static HttpResponseMessage Tags() => FakeHttpHandler.Json(HttpStatusCode.OK,
        """{"data":[{"id":"tag-invoiced","name":"invoiced"}]}""");

    private static string EntryJson(string id, long duration, string projectId, string tags = "") =>
        $$"""{"id":"{{id}}","start":"2026-11-03T14:00:00Z","end":"2026-11-03T16:00:00Z","duration":{{duration}},"description":"Feature {{id}}","project_id":"{{projectId}}","tags":[{{tags}}],"billable":true}""";

    [Fact]
    public void TestConnection_Success_ReturnsNull()
    {
        var handler = new FakeHttpHandler(_ => Projects());
        Assert.Null(new SolidtimeApiConnector(handler).TestConnection(ApiSettings));
    }

    [Fact]
    public void TestConnection_BadToken_ReturnsError()
    {
        var handler = new FakeHttpHandler(_ => Projects(HttpStatusCode.Unauthorized));
        var error = new SolidtimeApiConnector(handler).TestConnection(ApiSettings);
        Assert.Equal("401 Unauthorized", error);
    }

    [Fact]
    public void TestConnection_Unreachable_ReturnsError()
    {
        var handler = new FakeHttpHandler(_ => throw new HttpRequestException("No such host is known."));
        Assert.Contains("No such host is known.", new SolidtimeApiConnector(handler).TestConnection(ApiSettings));
    }

    [Fact]
    public void RunScript_AppendsApiSuffixToBareOrigin()
    {
        // Hosted solidtime serves v1 under {origin}/api; a bare origin must not 404.
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/tags")
            ? Tags()
            : request.RequestUri.AbsolutePath.EndsWith("/projects")
                ? Projects()
                : FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"data":[{{EntryJson("e1", 780, "p1")}}]}"""));

        new SolidtimeApiConnector(handler).RunScript(ApiSettings with { ApiEndpoint = "https://app.solidtime.io/" });

        Assert.All(handler.Requests, r => Assert.StartsWith("/api/v1/organizations/org-9", r.RequestUri!.AbsolutePath));
    }

    [Fact]
    public void SolidtimeUrls_NormalizesApiAndAuthBases()
    {
        // v1 routes live under /api; Passport OAuth routes live on the origin itself.
        Assert.Equal("https://app.solidtime.io/api", SolidtimeUrls.Api("https://app.solidtime.io/"));
        Assert.Equal("https://app.solidtime.io/api", SolidtimeUrls.Api("https://app.solidtime.io/api"));
        Assert.Equal("https://app.solidtime.io", SolidtimeUrls.Auth("https://app.solidtime.io/api"));
        Assert.Equal("https://app.solidtime.io", SolidtimeUrls.Auth("https://app.solidtime.io"));
    }

    [Fact]
    public void RunScript_MapsEntriesCarriesIdsAndSkipsOnlyInvoicedTag()
    {
        var handler = new FakeHttpHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/tags")) return Tags();
            if (path.EndsWith("/projects")) return Projects();
            return FakeHttpHandler.Json(HttpStatusCode.OK,
                $$"""
                {"data":[
                    {{EntryJson("e1", 780, "p1")}},
                    {{EntryJson("e2", 3720, "p2")}},
                    {{EntryJson("e3", 600, "p1", tags: "\"tag-invoiced\"")}},
                    {{EntryJson("e4", 600, "p1", tags: "\"tag-other\"")}}
                ]}
                """);
        });
        var entries = new SolidtimeApiConnector(handler).RunScript(ApiSettings);

        var website = entries.Single(e => e.Description == "Feature e1");
        Assert.Equal("Website", website.Project);
        Assert.Equal("Nov 03", website.TaskDate);
        Assert.Equal(0.25m, website.Hours); // rounded up to the quarter hour
        Assert.Equal("00:13", website.TimeSpent);
        Assert.Equal(85m, website.BillableRate); // the project's rate wins
        Assert.Equal("e1", website.Id); // the entry id rides along for post-finalize tagging

        var mobile = entries.Single(e => e.Description == "Feature e2");
        Assert.Equal("Mobile", mobile.Project);
        Assert.Equal("01:02", mobile.TimeSpent);
        Assert.Null(mobile.BillableRate); // project p2 has no rate; the picker falls back to the customer rate

        // Only the "invoiced" tag hides an entry; other tags no longer do.
        Assert.DoesNotContain(entries, e => e.Description == "Feature e3");
        Assert.Equal("e4", entries.Single(e => e.Description == "Feature e4").Id);
    }

    [Fact]
    public void RunScript_ReadsAllProjectPages()
    {
        // Laravel paginates the project list; a project on page 2 must still name and rate its entries.
        var handler = new FakeHttpHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/tags")) return Tags();
            if (!path.EndsWith("/projects"))
                return FakeHttpHandler.Json(HttpStatusCode.OK,
                    $$"""{"data":[{{EntryJson("e1", 780, "p1")}},{{EntryJson("e2", 3720, "p2")}}]}""");
            return request.RequestUri!.Query switch
            {
                "?page=1" => FakeHttpHandler.Json(HttpStatusCode.OK,
                    """{"data":[{"id":"p1","name":"Website","billable_rate":8500}]}"""),
                "?page=2" => FakeHttpHandler.Json(HttpStatusCode.OK,
                    """{"data":[{"id":"p2","name":"Mobile","billable_rate":10000}]}"""),
                _ => FakeHttpHandler.Json(HttpStatusCode.OK, """{"data":[]}"""),
            };
        });
        var entries = new SolidtimeApiConnector(handler).RunScript(ApiSettings);

        var mobile = entries.Single(e => e.Description == "Feature e2");
        Assert.Equal("Mobile", mobile.Project);
        Assert.Equal(100m, mobile.BillableRate);
    }

    [Fact]
    public void RunScript_UnpagedProjects_Terminates()
    {
        // A server that ignores ?page returns the same list on every request; the loop must stop.
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/tags")
            ? Tags()
            : request.RequestUri.AbsolutePath.EndsWith("/projects")
                ? Projects()
                : FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"data":[{{EntryJson("e1", 780, "p1")}}]}"""));

        var entries = new SolidtimeApiConnector(handler).RunScript(ApiSettings);

        Assert.Single(entries);
        Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith("/projects")));
    }

    [Fact]
    public void RunScript_AppliesCustomerRoundingOptions()
    {
        // A customer set to "no rounding" gets exact tracked time.
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/tags")
            ? Tags()
            : request.RequestUri.AbsolutePath.EndsWith("/projects")
                ? Projects()
                : FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"data":[{{EntryJson("e1", 780, "p1")}}]}"""));

        var entries = new SolidtimeApiConnector(handler)
            .RunScript(ApiSettings with { RoundingIncrementMinutes = 0 });

        Assert.Equal(780m / 3600m, entries.Single().Hours);
    }

    [Fact]
    public void RunScript_PagesUntilShortPage()
    {
        string Page(int first, int count) => "{\"data\":[" +
            string.Join(",", Enumerable.Range(first, count).Select(i => EntryJson($"e{i}", 780, "p1"))) + "]}";

        var handler = new FakeHttpHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/tags")
                ? Tags()
                : request.RequestUri.AbsolutePath.EndsWith("/projects")
                    ? Projects()
                    : request.RequestUri.Query.Contains("offset=0")
                        ? FakeHttpHandler.Json(HttpStatusCode.OK, Page(0, 500))
                        : FakeHttpHandler.Json(HttpStatusCode.OK, Page(500, 1)));

        var entries = new SolidtimeApiConnector(handler).RunScript(ApiSettings);

        Assert.Equal(501, entries.Count);
        Assert.Contains("offset=0", handler.Requests.Single(r => r.RequestUri!.Query.Contains("offset=0")).RequestUri!.Query);
        Assert.Contains("offset=500", handler.Requests.Single(r => r.RequestUri!.Query.Contains("offset=500")).RequestUri!.Query);
    }

    [Fact]
    public void RunScript_RequestFails_NoEntriesAndErrorReported()
    {
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/tags")
            ? Tags()
            : request.RequestUri.AbsolutePath.EndsWith("/projects")
                ? Projects()
                : FakeHttpHandler.Json(HttpStatusCode.InternalServerError, "{}"));

        var exception = Assert.Throws<InvalidOperationException>(() => new SolidtimeApiConnector(handler).RunScript(ApiSettings));
        Assert.Contains("500", exception.Message);
    }

    private static readonly SolidtimeSettings OAuthSettings = ApiSettings with
    {
        AuthMode = SolidtimeAuthMode.OAuth,
        ApiToken = "",
        OAuthClientId = "client-9",
        OAuthAccessToken = "expired-access",
        OAuthRefreshToken = "refresh-9",
        OAuthExpiresAt = DateTimeOffset.UtcNow.AddDays(-1),
    };

    private static HttpResponseMessage TokenResponse() => FakeHttpHandler.Json(HttpStatusCode.OK,
        """{"access_token":"fresh-access","refresh_token":"fresh-refresh","expires_in":3600}""");

    [Fact]
    public void RunScript_ExpiredAccessToken_RefreshesProactivelyAndPersists()
    {
        var refreshed = default(SolidtimeSettings);
        var handler = new FakeHttpHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/oauth/token"))
            {
                Assert.Contains("grant_type=refresh_token", FakeHttpHandler.Body(request));
                Assert.Contains("refresh_token=refresh-9", FakeHttpHandler.Body(request));
                return TokenResponse();
            }
            if (request.RequestUri!.AbsolutePath.EndsWith("/tags"))
                return Tags();
            if (request.RequestUri!.AbsolutePath.EndsWith("/projects"))
                return Projects();
            return FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"data":[{{EntryJson("e1", 780, "p1")}}]}""");
        });

        new SolidtimeApiConnector(handler, updated => refreshed = updated).RunScript(OAuthSettings);

        Assert.Equal("fresh-access", refreshed!.OAuthAccessToken);
        Assert.Equal("fresh-refresh", refreshed.OAuthRefreshToken);
        // Every projects call (page walk included) carried the refreshed token, not the stored expired one.
        var projectsRequests = handler.Requests
            .Where(r => r.Headers.Authorization != null && r.RequestUri!.AbsolutePath.EndsWith("/projects")).ToList();
        Assert.NotEmpty(projectsRequests);
        Assert.All(projectsRequests, r => Assert.Equal("Bearer fresh-access", r.Headers.Authorization!.ToString()));
    }

    [Fact]
    public void RunScript_ServerSideExpiry_RefreshOn401AndRetriesOnce()
    {
        var settings = OAuthSettings with { OAuthExpiresAt = DateTimeOffset.UtcNow.AddDays(1) }; // looks valid; server disagrees
        var projectsCalls = 0;
        var handler = new FakeHttpHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/oauth/token"))
                return TokenResponse();
            if (request.RequestUri!.AbsolutePath.EndsWith("/tags"))
                return Tags();
            if (request.RequestUri!.AbsolutePath.EndsWith("/projects"))
            {
                projectsCalls++;
                return projectsCalls == 1 ? Projects(HttpStatusCode.Unauthorized) : Projects();
            }
            return FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"data":[{{EntryJson("e1", 780, "p1")}}]}""");
        });

        Assert.NotEmpty(new SolidtimeApiConnector(handler).RunScript(settings));
        Assert.Equal(3, projectsCalls); // original 401 + refreshed retry + one more page probe
    }

    [Fact]
    public void RunScript_RevokedRefreshToken_ReportsReAuthenticationRequired()
    {
        var handler = new FakeHttpHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/oauth/token"))
                return FakeHttpHandler.Json(HttpStatusCode.BadRequest, "{}");
            return Projects();
        });

        var exception = Assert.Throws<InvalidOperationException>(() => new SolidtimeApiConnector(handler).RunScript(OAuthSettings));
        Assert.Contains("Re-authentication required", exception.Message);
    }

    // --- TagEntries (write path) ---

    /// <summary>Shared mock: GET /tags serves the invoiced tag (plus any extra names), POST /tags
    /// creates and records, GET /time-entries serves the given entries, PUT/PATCH succeed.</summary>
    private static FakeHttpHandler TagHandler(string entriesJson, List<string>? created = null,
        Func<string, HttpResponseMessage>? onPut = null, HttpResponseMessage? patchResponse = null) =>
        new(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/tags") && request.Method == HttpMethod.Get)
                return Tags();
            if (path.EndsWith("/tags") && request.Method == HttpMethod.Post)
            {
                var name = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(request)).RootElement
                    .GetProperty("name").GetString()!;
                created?.Add(name);
                return FakeHttpHandler.Json(HttpStatusCode.Created,
                    """{"data":{"id":"tag-NAME","name":"NAME"}}""".Replace("NAME", name));
            }
            if (request.Method == HttpMethod.Put)
                return onPut?.Invoke(path) ?? FakeHttpHandler.Json(HttpStatusCode.OK, """{"data":{}}""");
            if (request.Method == HttpMethod.Patch)
                return patchResponse ?? FakeHttpHandler.Json(HttpStatusCode.OK, """{"success":["e1","e2"],"error":[]}""");
            return FakeHttpHandler.Json(HttpStatusCode.OK, entriesJson);
        });

    private static string Entries(params string[] json) => $$"""{"data":[{{string.Join(",", json)}}]}""";

    [Fact]
    public void TagEntries_CreatesMissingTagsAndMergesExistingOnes()
    {
        var created = new List<string>();
        var handler = TagHandler(
            Entries(EntryJson("e1", 780, "p1", tags: "\"tag-other\""), EntryJson("e2", 600, "p1")),
            created);

        new SolidtimeApiConnector(handler).TagEntries(ApiSettings, ["e1", "e2"], ["invoiced", "Invoice00001", "2026"]);

        Assert.Equal(["Invoice00001", "2026"], created); // "invoiced" already existed
        var puts = handler.Requests.Where(r => r.Method == HttpMethod.Put).ToList();
        Assert.Equal(2, puts.Count); // differing merged lists rule out the bulk form
        var e1Tags = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(puts[0])).RootElement
            .GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ToList();
        Assert.Contains("tag-other", e1Tags); // merged, not replaced
        Assert.Contains("tag-invoiced", e1Tags);
        Assert.Equal(4, e1Tags.Count);
        var e2Tags = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(puts[1])).RootElement
            .GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ToList();
        Assert.Equal(3, e2Tags.Count);
        // start/end ride along: the API's update request requires them.
        var e1Body = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(puts[0])).RootElement;
        Assert.Equal("2026-11-03T14:00:00Z", e1Body.GetProperty("start").GetString());
        Assert.Equal("2026-11-03T16:00:00Z", e1Body.GetProperty("end").GetString());
    }

    [Fact]
    public void TagEntries_UsesBulkPatchWhenMergesAreIdentical()
    {
        var handler = TagHandler(Entries(EntryJson("e1", 780, "p1"), EntryJson("e2", 600, "p1")));

        new SolidtimeApiConnector(handler).TagEntries(ApiSettings, ["e1", "e2"], ["invoiced"]);

        var patch = Assert.Single(handler.Requests, r => r.Method == HttpMethod.Patch);
        var body = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(patch)).RootElement;
        Assert.Equal(["e1", "e2"], body.GetProperty("ids").EnumerateArray().Select(i => i.GetString()));
        Assert.Equal(["tag-invoiced"], body.GetProperty("changes").GetProperty("tags")
            .EnumerateArray().Select(t => t.GetString()));
        Assert.DoesNotContain(handler.Requests, r => r.Method == HttpMethod.Put); // one request per invoice
    }

    [Fact]
    public void TagEntries_ReTaggingIsIdempotent()
    {
        // Entries already carry the tags (plus their own): the merge adds nothing and the
        // resent lists carry no duplicates.
        var e1Tags = "\"tag-invoiced\",\"tag-Invoice00001\",\"tag-2026\",\"tag-a\"";
        var e2Tags = "\"tag-invoiced\",\"tag-Invoice00001\",\"tag-2026\"";
        var handler = TagHandler(Entries(EntryJson("e1", 780, "p1", tags: e1Tags), EntryJson("e2", 600, "p1", tags: e2Tags)));

        new SolidtimeApiConnector(handler).TagEntries(ApiSettings, ["e1", "e2"], ["invoiced", "Invoice00001", "2026"]);

        var puts = handler.Requests.Where(r => r.Method == HttpMethod.Put).ToList(); // differing lists → per-entry
        Assert.Equal(2, puts.Count);
        var e1 = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(puts[0])).RootElement
            .GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ToList();
        Assert.Equal(4, e1.Count); // the entry's own tag survived, nothing was added twice
        Assert.Equal(e1.Distinct().Count(), e1.Count);
        var e2 = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(puts[1])).RootElement
            .GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ToList();
        Assert.Equal(3, e2.Count);
        Assert.Equal(e2.Distinct().Count(), e2.Count);
    }

    [Fact]
    public void TagEntries_PerEntryFailureIsSurfacedAndOthersStillTagged()
    {
        // Bulk refused (older server) → per-entry PUT fallback; one entry fails, the other proceeds.
        var handler = TagHandler(
            Entries(EntryJson("e1", 780, "p1"), EntryJson("e2", 600, "p1")),
            patchResponse: FakeHttpHandler.Json(HttpStatusCode.UnprocessableEntity, """{"message":"bulk unsupported"}"""),
            onPut: path => path.EndsWith("/e1")
                ? FakeHttpHandler.Json(HttpStatusCode.UnprocessableEntity, """{"message":"Tag not found"}""")
                : FakeHttpHandler.Json(HttpStatusCode.OK, """{"data":{}}"""));

        var exception = Assert.Throws<InvalidOperationException>(
            () => new SolidtimeApiConnector(handler).TagEntries(ApiSettings, ["e1", "e2"], ["invoiced"]));

        Assert.Contains("e1", exception.Message);
        Assert.Contains("Tag not found", exception.Message);
        Assert.Equal(2, handler.Requests.Count(r => r.Method == HttpMethod.Put)); // e2 was still attempted
    }

    [Fact]
    public void TagEntries_MissingEntryIsSkippedNotFailed()
    {
        // An entry deleted after the pull has nothing left to tag; failing on it would make
        // every retry of the invoice fail forever.
        var handler = TagHandler(
            Entries(EntryJson("e1", 780, "p1")),
            patchResponse: FakeHttpHandler.Json(HttpStatusCode.UnprocessableEntity, "{}"));

        new SolidtimeApiConnector(handler).TagEntries(ApiSettings, ["e1", "e9"], ["invoiced"]);

        Assert.Single(handler.Requests, r => r.Method == HttpMethod.Put); // e1 still tagged
    }
}

public class SolidtimeOAuthServiceTests
{
    [Fact]
    public void ExchangeCode_ReturnsTokensAndSendsPkCE()
    {
        var bodies = new List<string>();
        var handler = new FakeHttpHandler(request =>
        {
            bodies.Add(FakeHttpHandler.Body(request));
            return TokenExchangeResponse();
        });
        var service = new SolidtimeOAuthService(handler);

        var tokens = service.ExchangeCode("https://solidtime.example/", "client-9", "the-code", "the-verifier");

        Assert.Equal("access-1", tokens.AccessToken);
        Assert.Equal("refresh-1", tokens.RefreshToken);
        Assert.True(tokens.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(55));
        var body = Assert.Single(bodies);
        Assert.Contains("grant_type=authorization_code", body);
        Assert.Contains("code=the-code", body);
        Assert.Contains("code_verifier=the-verifier", body);
        Assert.Contains("redirect_uri=" + Uri.EscapeDataString(SolidtimeOAuthService.RedirectUri), body);
    }

    private static HttpResponseMessage TokenExchangeResponse() => FakeHttpHandler.Json(HttpStatusCode.OK,
        """{"access_token":"access-1","refresh_token":"refresh-1","expires_in":3600}""");

    [Fact]
    public void GetOrganizations_ListsAccountMemberships()
    {
        var handler = new FakeHttpHandler(request =>
        {
            Assert.Equal("Bearer access-1", request.Headers.Authorization!.ToString());
            return FakeHttpHandler.Json(HttpStatusCode.OK,
                """{"data":[{"organization":{"id":"o1","name":"Acme Inc"}},{"organization":{"id":"o2","name":"Widget Co"}}]}""");
        });

        var organizations = new SolidtimeOAuthService(handler).GetOrganizations("https://solidtime.example", "access-1");

        Assert.Equal([("o1", "Acme Inc"), ("o2", "Widget Co")],
            organizations.Select(o => (o.Id, o.Name)));
    }

    [Fact]
    public async Task SignIn_PortBusy_ReportsErrorBeforeOpeningBrowser()
    {
        using var squatter = new HttpListener();
        squatter.Prefixes.Add(SolidtimeOAuthService.RedirectUri + "/");
        squatter.Start();
        try
        {
            var opened = false;
            var service = new SolidtimeOAuthService(new FakeHttpHandler(_ => TokenExchangeResponse()), _ => opened = true);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => System.Threading.Tasks.Task.Run(() => service.SignIn("https://solidtime.example", "client-9")));
            Assert.Contains("listener", exception.Message);
            Assert.False(opened); // never send the user to a sign-in that cannot complete
        }
        finally
        {
            squatter.Stop();
            squatter.Close();
        }
    }
}
