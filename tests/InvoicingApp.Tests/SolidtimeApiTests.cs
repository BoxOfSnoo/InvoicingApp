using System.Net;
using System.Text;
using InvoicingApp.Core;
using InvoicingApp.Data;
using Xunit;

namespace InvoicingApp.Tests;

internal sealed class FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken) =>
        Task.FromResult(Send(request, cancellationToken));

    protected override HttpResponseMessage Send(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return respond(request);
    }

    public static string Body(HttpRequestMessage request) =>
        request.Content is null ? "" : request.Content.ReadAsStringAsync().Result;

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

    private static string EntryJson(string id, long duration, string projectId, string tags = "") =>
        $$"""{"id":"{{id}}","start":"2026-11-03T14:00:00Z","duration":{{duration}},"description":"Feature {{id}}","project_id":"{{projectId}}","tags":[{{tags}}],"billable":true}""";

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
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/projects")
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
    public void RunScript_MapsEntriesAndSkipsTaggedAndRatesFallback()
    {
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/projects")
            ? Projects()
            : FakeHttpHandler.Json(HttpStatusCode.OK,
                $$"""
                {"data":[
                    {{EntryJson("e1", 780, "p1")}},
                    {{EntryJson("e2", 3720, "p2")}},
                    {{EntryJson("e3", 600, "p1", tags: "\"invoiced\"")}}
                ]}
                """));
        var entries = new SolidtimeApiConnector(handler).RunScript(ApiSettings);

        var website = entries.Single(e => e.Description == "Feature e1");
        Assert.Equal("Website", website.Project);
        Assert.Equal("Nov 03", website.TaskDate);
        Assert.Equal(0.25m, website.Hours); // rounded up to the quarter hour
        Assert.Equal("00:13", website.TimeSpent);
        Assert.Equal(85m, website.BillableRate); // the project's rate wins

        var mobile = entries.Single(e => e.Description == "Feature e2");
        Assert.Equal("Mobile", mobile.Project);
        Assert.Equal("01:02", mobile.TimeSpent);
        Assert.Null(mobile.BillableRate); // project p2 has no rate; the picker falls back to the customer rate
        Assert.DoesNotContain(entries, e => e.Description == "Feature e3"); // tagged = already invoiced, dropped
    }

    [Fact]
    public void RunScript_ReadsAllProjectPages()
    {
        // Laravel paginates the project list; a project on page 2 must still name and rate its entries.
        var handler = new FakeHttpHandler(request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/projects"))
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
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/projects")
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
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/projects")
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
            request.RequestUri!.AbsolutePath.EndsWith("/projects")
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
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/projects")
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
