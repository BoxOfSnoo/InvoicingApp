using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace InvoicingApp.Core;

public sealed record SolidtimeOrganization(string Id, string Name);

public sealed record SolidtimeOAuthTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt);

/// <summary>solidtime OAuth sign-in (Laravel Passport, authorization-code + PKCE, no client secret).
/// The loopback listener must be running before the browser opens so the redirect is never missed.
/// Organization discovery is a separate call because it needs the fresh access token.</summary>
public sealed class SolidtimeOAuthService(HttpMessageHandler handler)
{
    /// <summary>Fixed loopback callback; this exact URI must be registered on the Passport public client.</summary>
    public const string RedirectUri = "http://127.0.0.1:8237/callback";

    private readonly HttpClient _http = new(handler);
    private readonly Action<string> _openBrowser = url =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public SolidtimeOAuthService(HttpMessageHandler handler, Action<string> openBrowser) : this(handler)
        => _openBrowser = openBrowser;

    /// <summary>Runs the browser sign-in flow and returns the stored tokens.
    /// Throws InvalidOperationException when the port is busy, the user cancels, or the exchange fails.</summary>
    public SolidtimeOAuthTokens SignIn(string endpoint, string clientId)
    {
        var origin = SolidtimeUrls.Auth(endpoint);
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(64));
        var state = Base64Url(RandomNumberGenerator.GetBytes(16));

        using var listener = new HttpListener();
        listener.Prefixes.Add(RedirectUri + "/");
        try
        {
            listener.Start();
        }
        catch (HttpListenerException ex)
        {
            throw new InvalidOperationException(
                $"Cannot start the sign-in listener on {RedirectUri}: it may already be in use. Close the other sign-in and try again. ({ex.Message})");
        }

        var authorizeUrl =
            $"{origin}/oauth/authorize?response_type=code&client_id={Uri.EscapeDataString(clientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}&code_challenge={Challenge(verifier)}&code_challenge_method=S256&state={state}";
        _openBrowser(authorizeUrl);

        var contextTask = listener.GetContextAsync();
        if (!contextTask.Wait(TimeSpan.FromMinutes(5)))
            throw new InvalidOperationException("Sign-in timed out. Try again.");
        var context = contextTask.Result;

        var query = context.Request.QueryString;
        try
        {
            context.Response.StatusCode = 200;
            var body = System.Text.Encoding.UTF8.GetBytes("Sign-in complete. You can close this tab and return to InvoicingApp.");
            context.Response.OutputStream.Write(body, 0, body.Length);
        }
        catch { } // browser may hang up before we finish replying; the code is already in hand

        if (query["error"] is { } error)
            throw new InvalidOperationException($"solidtime refused the sign-in: {error}.");
        if (query["state"] != state)
            throw new InvalidOperationException("Sign-in failed: the browser returned an unexpected response. Try again.");
        if (query["code"] is not { } code)
            throw new InvalidOperationException("Sign-in failed: no authorization code returned. Try again.");

        return ExchangeCode(origin, clientId, code, verifier);
    }

    public SolidtimeOAuthTokens ExchangeCode(string endpoint, string clientId, string code, string verifier)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = clientId,
            ["redirect_uri"] = RedirectUri,
            ["code"] = code,
            ["code_verifier"] = verifier,
        });
        using var response = _http.PostAsync($"{SolidtimeUrls.Auth(endpoint)}/oauth/token", content).GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Sign-in failed: token exchange returned {(int)response.StatusCode} {response.StatusCode}.");

        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var root = doc.RootElement;
        return new SolidtimeOAuthTokens(
            root.GetProperty("access_token").GetString()!,
            root.GetProperty("refresh_token").GetString() ?? "",
            DateTimeOffset.UtcNow.AddSeconds(root.GetProperty("expires_in").GetInt32()));
    }

    /// <summary>Organizations of the signed-in account; one entry means it is used automatically,
    /// several mean the user picks (spec: organization auto-discovery).</summary>
    public IReadOnlyList<SolidtimeOrganization> GetOrganizations(string endpoint, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{SolidtimeUrls.Api(endpoint)}/v1/users/me/memberships");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = _http.Send(request);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Could not list organizations ({(int)response.StatusCode} {response.StatusCode}).");

        using var doc = JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var root = doc.RootElement;
        var data = root.ValueKind == JsonValueKind.Array ? root : root.GetProperty("data");
        var organizations = new List<SolidtimeOrganization>();
        foreach (var membership in data.EnumerateArray())
        {
            var organization = membership.GetProperty("organization");
            organizations.Add(new SolidtimeOrganization(
                organization.GetProperty("id").GetString() ?? "",
                organization.GetProperty("name").GetString() ?? ""));
        }
        return organizations;
    }

    private static string Challenge(string verifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        return Base64Url(hash);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
