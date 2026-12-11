using System;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>User session only. Passwords are never persisted; backend responses and tokens are never logged.</summary>
public static class ODAuthService
{
    public static bool IsAuthenticated { get; private set; }
    public static string Email { get; private set; }
    public static string DisplayName => IsAuthenticated ? _session?.DisplayName : null;
    public static string AccessToken => IsAuthenticated ? _session?.Token : null;
    public static int Version { get; private set; }
    public static event Action Changed;
    static Session _session;
    static Task<bool> _refresh;
    static ODGoogleAuthorization _google;
    public static bool GoogleSignInPending => _google != null && _google.Version == Version && _google.Scope == Scope && DateTime.UtcNow < _google.Deadline;
    static string Scope => ODApiConfig.Instance.AuthBaseUrl + "|" + ODApiConfig.Instance.BaseUrl;

    sealed class Session
    {
        public string Token, RefreshToken, Id, Email, DisplayName, Scope;
        public DateTime ExpiresUtc;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsAuthenticated = false; Email = null; _session = null; _refresh = null; _google = null; Changed = null; Version = 0;
    }

    /// <summary>Always revalidate saved credentials with the backend before opening any application window.</summary>
    public static async Task<bool> RestoreAsync()
    {
        int version = Version;
        try
        {
            string json = ODAuthStorage.Read();
            if (string.IsNullOrEmpty(json)) return false;
            var saved = Newtonsoft.Json.JsonConvert.DeserializeObject<Session>(json);
            if (saved == null || saved.Scope != Scope || string.IsNullOrWhiteSpace(saved.Id) || string.IsNullOrWhiteSpace(saved.RefreshToken))
            { ODAuthStorage.Clear(); return false; }
            if (version != Version) return false;
            _session = saved; Email = saved.Email;
            return await RefreshAsync();
        }
        catch { if (version == Version) Logout(); return false; }
    }

    public static async Task LoginAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Enter your email and password.");
        Logout();
        int version = Version;
        string scope = Scope;
        var data = await SendAsync("/login", new JObject { ["email"] = email.Trim(), ["password"] = password });
        var session = Parse(data, null, email.Trim());
        if (version != Version) throw new InvalidOperationException("Sign-in cancelled. Please try again.");
        if (scope != Scope) throw new InvalidOperationException("The server configuration changed. Please sign in again.");
        session.Scope = scope;
        Commit(session);
    }

    public static Task<bool> RefreshAsync()
    {
        if (_refresh != null) return _refresh;
        return _refresh = RefreshCoreAsync();
    }

    public static async Task RegisterAsync(string username, string email, string password)
    {
        string validation = RegistrationError(username, email, password);
        if (validation != null) throw new InvalidOperationException(validation);
        Logout();
        int version = Version;
        string scope = Scope;
        var data = await SendAsync("/register", new JObject
        {
            ["username"] = username.Trim(), ["email"] = email.Trim(), ["password"] = password,
        });
        var session = Parse(data, null, email.Trim(), username.Trim());
        if (version != Version) throw new InvalidOperationException("Account creation cancelled. Please try again.");
        if (scope != Scope) throw new InvalidOperationException("The server configuration changed. Please sign in again.");
        session.Scope = scope;
        Commit(session);
    }

    public static string RegistrationError(string username, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(username)) return "Enter your username.";
        if (username.Trim().Length > 50 || username.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
            return "Use a username of up to 50 characters on one line.";
        string address = (email ?? "").Trim();
        int at = address.IndexOf('@');
        if (address.Length > 254 || at <= 0 || at != address.LastIndexOf('@') || at == address.Length - 1 ||
            System.Linq.Enumerable.Any(address, char.IsWhiteSpace)) return "Enter a valid email address.";
        if (string.IsNullOrEmpty(password) || password.Length < 8) return "Use a password of at least 8 characters.";
        if (Encoding.UTF8.GetByteCount(password) > 72) return "Use a password of at most 72 UTF-8 bytes.";
        return null;
    }

    /// <summary>The backend owns the Google client credentials, state signature and code exchange.</summary>
    public static async Task<string> BeginGoogleAsync(bool createAccount = false)
    {
        Logout();
        int version = Version;
        string scope = Scope;
        var providers = await SendJsonAsync("/oauth/providers", null);
        bool enabled = false;
        if (providers is JArray list)
            foreach (var provider in list) if ((string)provider["id"] == "google") enabled = true;
        if (!enabled) throw new InvalidOperationException("Google sign-in is not enabled on this server yet.");
        var data = await SendAsync("/oauth/providers/google/authorize", null);
        if (version != Version || scope != Scope) throw new InvalidOperationException("Google sign-in cancelled. Please start again.");
        _google = new ODGoogleAuthorization(data, version, scope, createAccount);
        return _google.Url;
    }

    public static bool IsGoogleCallback(string url) => ODGoogleAuthorization.IsCallback(url);

    /// <summary>Consume a pending callback only once; never grant access from a link or Google token alone.</summary>
    public static async Task<bool> CompleteGoogleAsync(string url)
    {
        if (!IsGoogleCallback(url) || _google == null) return false;
        var flow = _google;
        _google = null;
        if (flow.Version != Version || flow.Scope != Scope || DateTime.UtcNow >= flow.Deadline)
            throw new InvalidOperationException("Google sign-in expired. Please start again.");
        string code = flow.ReadCode(url);
        var data = await SendAsync(flow.Register ? "/oauth/google/register" : "/oauth/google/login",
            new JObject { ["code"] = code, ["state"] = flow.State, ["codeVerifier"] = flow.Verifier });
        var session = Parse(data, null);
        if (flow.Version != Version || flow.Scope != Scope)
            throw new InvalidOperationException("Google sign-in cancelled. Please start again.");
        session.Scope = flow.Scope;
        Commit(session);
        return true;
    }

    static async Task<bool> RefreshCoreAsync()
    {
        int version = Version;
        var previous = _session;
        try
        {
            if (previous == null || previous.Scope != Scope) { Logout(); return false; }
            var data = await SendAsync("/refresh", new JObject { ["sessionId"] = previous.Id, ["refreshToken"] = previous.RefreshToken });
            var session = Parse(data, previous.Id, previous.Email, previous.DisplayName);
            if (version != Version) return false;
            session.Scope = previous.Scope;
            Commit(session);
            return true;
        }
        catch { if (version == Version) Logout(); return false; }
        finally { if (version == Version) _refresh = null; }
    }

    public static async Task<string> RequireTokenAsync()
    {
        if (!IsAuthenticated || _session == null) throw new InvalidOperationException("Sign in to continue.");
        if (_session.Scope != Scope) { Logout(); throw new InvalidOperationException("The server configuration changed. Please sign in again."); }
        if (_session.ExpiresUtc <= DateTime.UtcNow.AddSeconds(30) && !await RefreshAsync())
            throw new InvalidOperationException("Your session expired. Please sign in again.");
        return AccessToken;
    }

    public static async Task<bool> RecoverUnauthorizedAsync(string rejectedToken)
    {
        if (!IsAuthenticated) return false;
        // Another request may already have rotated this token. Do not refresh twice.
        if (AccessToken != rejectedToken) return true;
        return await RefreshAsync();
    }

    static void Commit(Session session)
    {
        bool changed = !IsAuthenticated || Email != session.Email || DisplayName != session.DisplayName;
        _session = session; Email = session.Email;
        // A storage failure must not leave a live refresh token in an unprotected fallback file.
        try { ODAuthStorage.Write(Newtonsoft.Json.JsonConvert.SerializeObject(session)); }
        catch { ODAuthStorage.Clear(); }
        IsAuthenticated = true;
        if (changed) Changed?.Invoke();
    }

    public static void Logout()
    {
        ++Version; _session = null; _refresh = null; _google = null; Email = null; IsAuthenticated = false;
        ODAuthStorage.Clear(); Changed?.Invoke();
    }

    static Session Parse(JObject data, string previousId, string previousEmail = null, string previousName = null)
    {
        string token = (string)(data["token"] ?? data["accessToken"]);
        string refresh = (string)(data["refreshToken"] ?? data["refresh_token"]);
        string id = (string)(data["sessionId"] ?? data["session_id"] ?? data["session"]) ?? previousId;
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(refresh) || string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("The authentication service returned an incomplete session.");
        DateTime expires = DateTime.MaxValue;
        string rawExpiry = (string)(data["expiresAt"] ?? data["expires_at"]);
        if (DateTime.TryParse(rawExpiry, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date)) expires = date;
        // expiresAt can describe the refresh session. The JWT's exp is the access-token deadline.
        JObject claims;
        try
        {
            string payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight((payload.Length + 3) / 4 * 4, '=');
            claims = JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            long? seconds = (long?)claims["exp"];
            if (seconds.HasValue)
            {
                var jwtExpiry = DateTimeOffset.FromUnixTimeSeconds(seconds.Value).UtcDateTime;
                if (jwtExpiry < expires) expires = jwtExpiry;
            }
        }
        catch { throw new InvalidOperationException("The authentication service returned an invalid access token."); }
        if (expires <= DateTime.UtcNow) throw new InvalidOperationException("The authentication service returned an expired session.");
        string email = FirstNonBlank((string)data["email"], (string)claims["email"], previousEmail);
        string name = FirstNonBlank((string)data["displayName"], (string)data["username"],
            (string)claims["name"], (string)claims["preferred_username"], previousName);
        // Current backend sessions expose email only. Never reuse a prototype identity.
        if (name == null && email != null)
        {
            int at = email.IndexOf('@');
            name = FirstNonBlank(at >= 0 ? email.Substring(0, at) : email);
        }
        return new Session { Token = token, RefreshToken = refresh, Id = id, ExpiresUtc = expires,
            Email = email, DisplayName = name };
    }

    static string FirstNonBlank(params string[] values)
    {
        foreach (string value in values)
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        return null;
    }

    static async Task<JObject> SendAsync(string path, JObject payload)
    {
        var result = await SendJsonAsync(path, payload);
        if (result is JObject data) return data;
        throw new InvalidOperationException("The authentication service returned an invalid response.");
    }

    static async Task<JToken> SendJsonAsync(string path, JObject payload)
    {
        string url = ODApiConfig.Instance.AuthBaseUrl + path;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new InvalidOperationException("Check the authentication service URL in API Config.");
        using var request = new UnityWebRequest(url, payload == null ? "GET" : "POST");
        if (payload != null) request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Newtonsoft.Json.Formatting.None)));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Accept", "application/json");
        request.timeout = Mathf.Max(1, ODApiConfig.Instance.timeoutSeconds);
        try { await request.SendWebRequest(); }
        catch
        {
            if (request.responseCode == 0)
                throw new InvalidOperationException("Cannot reach the authentication service. Please try again.");
        }
        if (request.result != UnityWebRequest.Result.Success)
        {
            if (path == "/register" && request.responseCode == 409)
                throw new InvalidOperationException("This email already has an account. Use Sign in instead.");
            if (path == "/register" && request.responseCode == 400)
                throw new InvalidOperationException("Check your username, email and password, then try again.");
            if (path.StartsWith("/oauth/", StringComparison.Ordinal))
            {
                string errorCode = null;
                try { errorCode = (string)JObject.Parse(request.downloadHandler.text)["error"]?["code"]; } catch { }
                if (path == "/oauth/google/login" && request.responseCode == 404 && errorCode == "OAUTH_ACCOUNT_NOT_FOUND")
                    throw new ODGoogleAccountNotLinkedException();
                if (request.responseCode == 404) throw new InvalidOperationException("Google sign-in is not available on this server.");
                if (request.responseCode == 409) throw new InvalidOperationException("This account already exists. Use Sign in with Google or your email and password.");
                if (request.responseCode == 401 || request.responseCode == 403) throw new InvalidOperationException("Google sign-in was rejected or expired. Please start again.");
            }
            if (request.responseCode == 401 || request.responseCode == 403)
                throw new InvalidOperationException("Email or password incorrect, or session expired.");
            if (request.responseCode == 429) throw new InvalidOperationException("Too many attempts. Please wait and try again.");
            throw new InvalidOperationException("Authentication unavailable. Check the service address and try again.");
        }
        try { return JToken.Parse(request.downloadHandler.text); }
        catch { throw new InvalidOperationException("The authentication service returned an invalid response."); }
    }
}
