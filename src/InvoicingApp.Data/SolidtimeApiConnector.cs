using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using InvoicingApp.Core;

namespace InvoicingApp.Data;

/// <summary>solidtime REST API connector. Bearer-authenticated; pages unbilled time
/// entries (billable, not running, without the "invoiced" tag) and rounds hours via the
/// customer's rounding options carried in the settings. Also the write path for tagging
/// entries after invoicing. In OAuth mode, an expired access token is refreshed and the new
/// tokens are reported through the constructor callback so the caller can persist them.</summary>
public sealed class SolidtimeApiConnector : ISolidtimeConnector
{
    private const int PageSize = 500;

    private readonly HttpClient _http;
    private readonly Action<SolidtimeSettings>? _onTokensRefreshed;

    public SolidtimeApiConnector(HttpMessageHandler handler, Action<SolidtimeSettings>? onTokensRefreshed = null)
    {
        _http = new HttpClient(handler);
        _onTokensRefreshed = onTokensRefreshed;
    }

    public string? TestConnection(SolidtimeSettings settings)
    {
        try
        {
            // One projects call validates endpoint, credentials, and organization id.
            using var response = Send(new Session(settings), HttpMethod.Get, ProjectsUrl(settings, 1));
            if (!response.IsSuccessStatusCode)
            {
                var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                return ServerMessage(body) is { } message
                    ? $"{(int)response.StatusCode} {response.StatusCode}: {message}"
                    : $"{(int)response.StatusCode} {response.StatusCode}";
            }
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public IReadOnlyList<SolidtimeEntry> RunScript(SolidtimeSettings settings)
    {
        try
        {
            var session = new Session(settings);
            // Laravel paginates the project list; projects beyond page 1 would lose their
            // name and rate and their entries would be silently dropped. Walk pages until
            // one comes back empty (paginated server) or adds nothing new (unpaginated server).
            var projects = new Dictionary<string, (string Name, long? BillableRateCents)>();
            for (var page = 1; ; page++)
            {
                using var projectsResponse = Send(session, HttpMethod.Get, ProjectsUrl(settings, page));
                RequireSuccess(projectsResponse, "projects");
                var parsed = ParseProjects(projectsResponse);
                var added = 0;
                foreach (var project in parsed)
                    if (projects.TryAdd(project.Key, project.Value)) added++;
                if (parsed.Count == 0 || added == 0) break;
            }

            // Unbilled = no "invoiced" tag: resolve the tag id once per pull (the tag may not
            // exist yet, in which case nothing is filtered). Other tags no longer hide entries.
            var invoicedTagId = AllTags(session).GetValueOrDefault("invoiced");

            var entries = new List<SolidtimeEntry>();
            for (var offset = 0; ; offset += PageSize)
            {
                using var response = Send(session, HttpMethod.Get, EntriesUrl(session.Settings, offset));
                RequireSuccess(response, "time entries");
                var page = ParseEntries(response);
                foreach (var entry in page)
                {
                    if (invoicedTagId is not null && entry.Tags.Contains(invoicedTagId)) continue; // already invoiced
                    if (!projects.TryGetValue(entry.ProjectId, out var project)) continue;
                    entries.Add(new SolidtimeEntry(
                        project.Name,
                        DateTime.Parse(entry.Start, CultureInfo.InvariantCulture).ToString("MMM dd", CultureInfo.InvariantCulture),
                        SolidtimeRounding.Round(entry.DurationSeconds, session.Settings.RoundingIncrementMinutes, session.Settings.RoundingDirection),
                        entry.Description,
                        $"{entry.DurationSeconds / 3600:00}:{entry.DurationSeconds % 3600 / 60:00}",
                        project.BillableRateCents is { } cents ? cents / 100m : null,
                        entry.Id));
                }
                if (page.Count < PageSize) break;
            }

            return entries.OrderBy(e => e.Project).ThenBy(e => e.TaskDate).ToList();
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"solidtime API request failed: {ex.Message}", ex);
        }
    }

    private static void RequireSuccess(HttpResponseMessage response, string what)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"solidtime API request failed: {(int)response.StatusCode} {response.StatusCode} ({what}).");
    }

    private sealed class Session(SolidtimeSettings settings)
    {
        public SolidtimeSettings Settings = settings;
    }

    private HttpResponseMessage Send(Session session, HttpMethod method, string url, Func<HttpContent>? body = null)
    {
        // Proactive refresh shortly before expiry avoids one wasted 401 round-trip.
        if (session.Settings.AuthMode == SolidtimeAuthMode.OAuth &&
            session.Settings.OAuthExpiresAt <= DateTimeOffset.UtcNow.AddSeconds(30))
            Refresh(session);

        var response = SendOnce(session.Settings, method, url, body);
        if (response.StatusCode == HttpStatusCode.Unauthorized && session.Settings.AuthMode == SolidtimeAuthMode.OAuth)
        {
            // Expired token: refresh once and retry the original request once.
            response.Dispose();
            Refresh(session);
            response = SendOnce(session.Settings, method, url, body);
        }
        return response;
    }

    private HttpResponseMessage SendOnce(SolidtimeSettings settings, HttpMethod method, string url, Func<HttpContent>? body)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.BearerToken);
        // JSON Accept keeps Laravel answering API calls with JSON errors instead of a login-page redirect.
        request.Headers.Accept.ParseAdd("application/json");
        if (body is not null) request.Content = body();
        return _http.Send(request);
    }

    /// <summary>Laravel error bodies are {"message": "..."}; surfaced so a 401 says more than "Unauthorized".</summary>
    private static string? ServerMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object &&
                   doc.RootElement.TryGetProperty("message", out var message) &&
                   message.ValueKind == JsonValueKind.String
                ? message.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Refresh(Session session)
    {
        var settings = session.Settings;
        if (string.IsNullOrEmpty(settings.OAuthRefreshToken))
            throw new InvalidOperationException("Re-authentication required: no refresh token is stored. Sign in again.");

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = settings.OAuthRefreshToken,
            ["client_id"] = settings.OAuthClientId,
        });
        using var response = _http.PostAsync($"{SolidtimeUrls.Auth(settings.ApiEndpoint)}/oauth/token", content)
            .GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"Re-authentication required: token refresh failed ({(int)response.StatusCode} {response.StatusCode}). Sign in again.");

        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var root = doc.RootElement;
        session.Settings = settings with
        {
            OAuthAccessToken = root.GetProperty("access_token").GetString()!,
            OAuthRefreshToken = root.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() ?? "" : settings.OAuthRefreshToken,
            OAuthExpiresAt = DateTimeOffset.UtcNow.AddSeconds(root.GetProperty("expires_in").GetInt32()),
        };
        _onTokensRefreshed?.Invoke(session.Settings);
    }

    private static string ProjectsUrl(SolidtimeSettings settings, int page) =>
        $"{SolidtimeUrls.Api(settings.ApiEndpoint)}/v1/organizations/{settings.ApiOrganizationId}/projects?page={page}";

    private static string EntriesUrl(SolidtimeSettings settings, int offset) =>
        $"{SolidtimeUrls.Api(settings.ApiEndpoint)}/v1/organizations/{settings.ApiOrganizationId}/time-entries" +
        $"?billable=true&active=false&limit={PageSize}&offset={offset}";

    private static string TagsUrl(SolidtimeSettings settings) =>
        $"{SolidtimeUrls.Api(settings.ApiEndpoint)}/v1/organizations/{settings.ApiOrganizationId}/tags";

    private static string TimeEntriesUrl(SolidtimeSettings settings) =>
        $"{SolidtimeUrls.Api(settings.ApiEndpoint)}/v1/organizations/{settings.ApiOrganizationId}/time-entries";

    /// <summary>Pagination wrappers vary ({data:[...]} vs a bare array); accept both.</summary>
    private static JsonElement DataArray(JsonDocument document)
    {
        var root = document.RootElement;
        return root.ValueKind == JsonValueKind.Array ? root : root.GetProperty("data");
    }

    private static Dictionary<string, (string Name, long? BillableRateCents)> ParseProjects(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var projects = new Dictionary<string, (string, long?)>();
        foreach (var project in DataArray(doc).EnumerateArray())
            projects[project.GetProperty("id").GetString()!] = (
                project.GetProperty("name").GetString() ?? "",
                project.TryGetProperty("billable_rate", out var rate) && rate.ValueKind == JsonValueKind.Number
                    ? rate.GetInt64() : null);
        return projects;
    }

    private sealed record ApiEntry(string Id, string ProjectId, string Start, string End, long DurationSeconds, string Description, List<string> Tags);

    private static List<ApiEntry> ParseEntries(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var entries = new List<ApiEntry>();
        foreach (var entry in DataArray(doc).EnumerateArray())
        {
            entries.Add(new ApiEntry(
                entry.GetProperty("id").GetString() ?? "",
                entry.GetProperty("project_id").GetString() ?? "",
                entry.GetProperty("start").GetString() ?? "",
                entry.TryGetProperty("end", out var end) ? end.GetString() ?? "" : "",
                entry.GetProperty("duration").GetInt64(),
                entry.GetProperty("description").GetString() ?? "",
                entry.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array
                    ? tags.EnumerateArray().Select(t => t.GetString() ?? "").ToList() : []));
        }
        return entries;
    }

    /// <summary>Walks the tag list into a name → id map. Paginated servers end with an empty
    /// page; unpaginated ones repeat the first page, so a page that adds nothing new ends the walk.</summary>
    private Dictionary<string, string> AllTags(Session session)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var page = 1; ; page++)
        {
            using var response = Send(session, HttpMethod.Get, $"{TagsUrl(session.Settings)}?page={page}");
            RequireSuccess(response, "tags");
            var parsed = ParseTags(response);
            var added = 0;
            foreach (var (id, name) in parsed)
                if (map.TryAdd(name, id)) added++;
            if (parsed.Count == 0 || added == 0) break;
        }
        return map;
    }

    private static List<(string Id, string Name)> ParseTags(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        return DataArray(doc).EnumerateArray()
            .Select(tag => (Id: tag.GetProperty("id").GetString() ?? "", Name: tag.GetProperty("name").GetString() ?? ""))
            .Where(tag => tag.Id.Length > 0 && tag.Name.Length > 0)
            .ToList();
    }

    private string CreateTag(Session session, string name)
    {
        using var response = Send(session, HttpMethod.Post, TagsUrl(session.Settings),
            () => new StringContent(JsonSerializer.Serialize(new { name }), Encoding.UTF8, "application/json"));
        RequireSuccess(response, "tags");
        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var root = doc.RootElement;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data)) root = data;
        return root.GetProperty("id").GetString() ??
            throw new InvalidOperationException("The tags response carried no id.");
    }

    /// <summary>Pages the time-entry index until every wanted id is found or the list runs out.
    /// The API has no single-entry fetch, so this is how current tags and start/end are read
    /// for the merge and the per-entry fallback.</summary>
    private Dictionary<string, ApiEntry> FetchEntries(Session session, IReadOnlyList<string> wanted)
    {
        var wantedIds = wanted.ToHashSet();
        var found = new Dictionary<string, ApiEntry>();
        for (var offset = 0; ; offset += PageSize)
        {
            using var response = Send(session, HttpMethod.Get, $"{TimeEntriesUrl(session.Settings)}?limit={PageSize}&offset={offset}");
            RequireSuccess(response, "time entries");
            var page = ParseEntries(response);
            foreach (var entry in page)
                if (wantedIds.Contains(entry.Id)) found[entry.Id] = entry;
            if (page.Count < PageSize || found.Count == wanted.Count) break;
        }
        return found;
    }

    /// <summary>Bulk tag update in one request. Returns the ids the server did not confirm —
    /// a request-level failure returns every id so the caller can retry them individually.</summary>
    private List<string> BulkPatchTags(Session session, List<string> ids, List<string> tagIds)
    {
        try
        {
            using var response = Send(session, HttpMethod.Patch, TimeEntriesUrl(session.Settings),
                () => new StringContent(
                    JsonSerializer.Serialize(new { ids, changes = new { tags = tagIds } }),
                    Encoding.UTF8, "application/json"));
            if (!response.IsSuccessStatusCode) return ids;
            using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            // {"success": [...], "error": [...]} — per-entry failures, no data wrapper.
            return doc.RootElement.ValueKind == JsonValueKind.Object &&
                   doc.RootElement.TryGetProperty("error", out var errors) && errors.ValueKind == JsonValueKind.Array
                ? errors.EnumerateArray().Select(e => e.GetString() ?? "").Where(id => id.Length > 0).ToList()
                : [];
        }
        catch (JsonException)
        {
            return ids; // Unparseable body: retry individually rather than assume success.
        }
    }

    /// <summary>Per-entry tag update; null on success, else the error text. start/end are resent
    /// because the API's update request requires them.</summary>
    private string? PutEntryTags(Session session, string id, ApiEntry entry, List<string> tagIds)
    {
        using var response = Send(session, HttpMethod.Put, $"{TimeEntriesUrl(session.Settings)}/{id}",
            () => new StringContent(
                JsonSerializer.Serialize(new { start = entry.Start, end = entry.End, tags = tagIds }),
                Encoding.UTF8, "application/json"));
        if (response.IsSuccessStatusCode) return null;
        var message = ServerMessage(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        return $"{(int)response.StatusCode} {response.StatusCode}{(message is null ? "" : $": {message}")}";
    }

    public void TagEntries(SolidtimeSettings settings, IReadOnlyList<string> entryIds, IReadOnlyList<string> tagNames)
    {
        try
        {
            var session = new Session(settings);
            var wanted = entryIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
            if (wanted.Count == 0) return;

            // Resolve tag names to ids, creating the ones solidtime does not have yet.
            var tags = AllTags(session);
            foreach (var name in tagNames.Distinct(StringComparer.OrdinalIgnoreCase))
                if (!tags.ContainsKey(name))
                    tags[name] = CreateTag(session, name);
            var newTagIds = tagNames.Select(name => tags[name]).Distinct().ToList();

            // Read each entry's current tags and start/end (the API has no single-entry fetch).
            var found = FetchEntries(session, wanted);
            var failures = new List<string>();
            var plans = new List<(string Id, ApiEntry Entry, List<string> Tags)>();
            foreach (var id in wanted)
            {
                if (!found.TryGetValue(id, out var entry))
                {
                    // Deleted in solidtime after the pull: nothing left to tag, and failing
                    // here would make every retry of the invoice fail forever.
                    continue;
                }
                // Merge: keep the entry's existing tags and add the new ones — re-tagging
                // adds nothing, so the operation is idempotent by construction.
                plans.Add((id, entry, entry.Tags.Union(newTagIds).ToList()));
            }

            // One bulk request when every entry ends up with the same tag list; otherwise (or
            // when the server refuses the bulk form) per-entry PUT, which also gives per-entry errors.
            if (plans.Count > 0 && plans.Select(p => string.Join(',', p.Tags)).Distinct().Count() == 1)
            {
                var unconfirmed = BulkPatchTags(session, plans.Select(p => p.Id).ToList(), plans[0].Tags);
                plans = plans.Where(p => unconfirmed.Contains(p.Id)).ToList();
            }
            foreach (var plan in plans)
            {
                var error = PutEntryTags(session, plan.Id, plan.Entry, plan.Tags);
                if (error is not null) failures.Add($"{plan.Id}: {error}");
            }

            if (failures.Count > 0)
                throw new InvalidOperationException(
                    $"Tagging failed for {failures.Count} of {wanted.Count} entries: {string.Join("; ", failures)}.");
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"solidtime API request failed: {ex.Message}", ex);
        }
    }
}
