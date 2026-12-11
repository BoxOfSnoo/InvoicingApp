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

/// <summary>solidtime REST API connector (read-only). Bearer-authenticated; pages unbilled time
/// entries (billable, not running, empty tags) and rounds hours via the customer's rounding options
/// carried in the settings. In OAuth mode, an expired access token is refreshed and the new tokens
/// are reported through the constructor callback so the caller can persist them.</summary>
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
            using var response = Send(new Session(settings), ProjectsUrl(settings, 1));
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
                using var projectsResponse = Send(session, ProjectsUrl(settings, page));
                RequireSuccess(projectsResponse, "projects");
                var parsed = ParseProjects(projectsResponse);
                var added = 0;
                foreach (var project in parsed)
                    if (projects.TryAdd(project.Key, project.Value)) added++;
                if (parsed.Count == 0 || added == 0) break;
            }

            var entries = new List<SolidtimeEntry>();
            for (var offset = 0; ; offset += PageSize)
            {
                using var response = Send(session, EntriesUrl(session.Settings, offset));
                RequireSuccess(response, "time entries");
                var page = ParseEntries(response);
                foreach (var entry in page)
                {
                    if (entry.Tags.Count > 0) continue; // tagged = already invoiced, same convention as the SQL script
                    if (!projects.TryGetValue(entry.ProjectId, out var project)) continue;
                    entries.Add(new SolidtimeEntry(
                        project.Name,
                        DateTime.Parse(entry.Start, CultureInfo.InvariantCulture).ToString("MMM dd", CultureInfo.InvariantCulture),
                        SolidtimeRounding.Round(entry.DurationSeconds, session.Settings.RoundingIncrementMinutes, session.Settings.RoundingDirection),
                        entry.Description,
                        $"{entry.DurationSeconds / 3600:00}:{entry.DurationSeconds % 3600 / 60:00}",
                        project.BillableRateCents is { } cents ? cents / 100m : null));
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

    private HttpResponseMessage Send(Session session, string url)
    {
        // Proactive refresh shortly before expiry avoids one wasted 401 round-trip.
        if (session.Settings.AuthMode == SolidtimeAuthMode.OAuth &&
            session.Settings.OAuthExpiresAt <= DateTimeOffset.UtcNow.AddSeconds(30))
            Refresh(session);

        var response = Get(session.Settings, url);
        if (response.StatusCode == HttpStatusCode.Unauthorized && session.Settings.AuthMode == SolidtimeAuthMode.OAuth)
        {
            // Expired token: refresh once and retry the original request once.
            response.Dispose();
            Refresh(session);
            response = Get(session.Settings, url);
        }
        return response;
    }

    private HttpResponseMessage Get(SolidtimeSettings settings, string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.BearerToken);
        // JSON Accept keeps Laravel answering API calls with JSON errors instead of a login-page redirect.
        request.Headers.Accept.ParseAdd("application/json");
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

    private sealed record ApiEntry(string ProjectId, string Start, long DurationSeconds, string Description, List<string> Tags);

    private static List<ApiEntry> ParseEntries(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var entries = new List<ApiEntry>();
        foreach (var entry in DataArray(doc).EnumerateArray())
        {
            entries.Add(new ApiEntry(
                entry.GetProperty("project_id").GetString() ?? "",
                entry.GetProperty("start").GetString() ?? "",
                entry.GetProperty("duration").GetInt64(),
                entry.GetProperty("description").GetString() ?? "",
                entry.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array
                    ? tags.EnumerateArray().Select(t => t.GetString() ?? "").ToList() : []));
        }
        return entries;
    }
}
