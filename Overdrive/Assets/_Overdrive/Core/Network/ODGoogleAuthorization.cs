using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

/// <summary>One short-lived browser authorization. Secrets stay in memory, never in the return link.</summary>
internal sealed class ODGoogleAuthorization
{
    // A configured HTTPS callback page forwards code/state (not tokens/verifier) to this app link.
    internal const string Callback = "overdrive://auth/google";
    internal readonly string Url, State, Verifier, Scope;
    internal readonly int Version;
    internal readonly bool Register;
    internal readonly DateTime Deadline = DateTime.UtcNow.AddMinutes(10);

    internal ODGoogleAuthorization(JObject data, int version, string scope, bool register)
    {
        Url = (string)data["url"]; State = (string)data["state"]; Verifier = (string)data["codeVerifier"];
        Version = version; Scope = scope; Register = register;
        if (string.IsNullOrWhiteSpace(State) || string.IsNullOrWhiteSpace(Verifier) || Verifier.Length < 43 || Verifier.Length > 128 ||
            !Uri.TryCreate(Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "accounts.google.com" || uri.Port != 443 || uri.UserInfo.Length != 0 ||
            uri.AbsolutePath != "/o/oauth2/v2/auth" || uri.Fragment.Length != 0)
            throw new InvalidOperationException("The server returned an invalid Google authorization.");
        var query = Query(uri);
        using var sha = SHA256.Create();
        string challenge = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(Verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        if (Value(query, "state") != State || Value(query, "code_challenge") != challenge ||
            Value(query, "code_challenge_method") != "S256" || Value(query, "response_type") != "code" ||
            !Uri.TryCreate(Value(query, "redirect_uri"), UriKind.Absolute, out var redirect) ||
            redirect.Scheme != "https" || redirect.UserInfo.Length != 0 || redirect.Fragment.Length != 0)
            throw new InvalidOperationException("Google needs a valid HTTPS callback and PKCE configuration on the backend.");
    }

    internal static bool IsCallback(string url)
    {
        return url != null && url.Length < 16384 && Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            uri.Scheme == "overdrive" && uri.Host == "auth" && uri.AbsolutePath == "/google" &&
            uri.UserInfo.Length == 0 && uri.Port == -1 && uri.Fragment.Length == 0;
    }

    internal string ReadCode(string url)
    {
        var query = Query(new Uri(url));
        if (Value(query, "state") != State)
            throw new InvalidOperationException("Google sign-in could not be verified. Please start again.");
        if (query.ContainsKey("error"))
            throw new InvalidOperationException("Google sign-in was declined or cancelled.");
        string code = Value(query, "code");
        if (string.IsNullOrWhiteSpace(code)) throw new InvalidOperationException("Google did not return an authorization code.");
        return code;
    }

    static string Value(Dictionary<string, string> query, string key) => query.TryGetValue(key, out var value) ? value : null;

    static Dictionary<string, string> Query(Uri uri)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in uri.Query.TrimStart('?').Split('&'))
        {
            if (pair.Length == 0) continue;
            int split = pair.IndexOf('=');
            string key = Uri.UnescapeDataString((split < 0 ? pair : pair.Substring(0, split)).Replace('+', ' '));
            string value = split < 0 ? "" : Uri.UnescapeDataString(pair.Substring(split + 1).Replace('+', ' '));
            if (values.ContainsKey(key)) throw new InvalidOperationException("The Google return link is invalid. Please start again.");
            values.Add(key, value);
        }
        return values;
    }
}

public sealed class ODGoogleAccountNotLinkedException : InvalidOperationException
{
    public ODGoogleAccountNotLinkedException() : base("No Google account linked yet. Choose Create account with Google, or use your email and password.") { }
}
