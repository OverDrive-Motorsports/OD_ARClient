/**
 ##
 ## OverDrive 2026
 ## All Technical rights reserved
 ##
 ## ODApiConfig - Backend connection settings (gateway URL, auth token,
 ## championship code). Loaded from Resources/ODApiConfig when the asset
 ## exists, otherwise falls back to local-development defaults.
 ##
 */

using UnityEngine;

/// <summary>
/// The asset lives in Core/Resources/ODApiConfig.asset and is git-ignored
/// because it holds the gateway token. Create it from
/// Assets > Create > Overdrive > API Config when it's missing.
/// </summary>
[CreateAssetMenu(fileName = "ODApiConfig", menuName = "Overdrive/API Config")]
public class ODApiConfig : ScriptableObject
{
    [Tooltip("Gateway URL used in the Editor.")]
    public string editorBaseUrl = "https://macbook-pro-de-anthony.tail8afd03.ts.net:9443";

    [Tooltip("Gateway URL used on the headset. The private Tailscale Serve address requires an authorized Tailscale connection.")]
    public string deviceBaseUrl = "https://macbook-pro-de-anthony.tail8afd03.ts.net:9443";

    [HideInInspector, System.Obsolete("Protected requests now use the signed-in user's JWT, never this shared token.")]
    public string authToken = "";

    [Header("User authentication")]
    [Tooltip("Auth service URL in the Editor. /login and /refresh are appended to this URL.")]
    public string editorAuthBaseUrl = "https://macbook-pro-de-anthony.tail8afd03.ts.net:9444";

    [Tooltip("Auth service URL on Quest. Empty uses the gateway's host on port 3001. May include a proxy prefix.")]
    public string deviceAuthBaseUrl = "https://macbook-pro-de-anthony.tail8afd03.ts.net:9444";

    [Tooltip("Championship code exposed by championship-service (OpenF1 ingestion uses \"f1\").")]
    public string championshipCode = "f1";

    [Tooltip("OpenF1 session_key of a session to always show (e.g. 9998), or a full backend id " +
             "(\"openf1:session:9998\"). Empty = sessions found through the championship's events only.")]
    public string sessionKey = "";

    [Tooltip("Per-request timeout, in seconds.")]
    public int timeoutSeconds = 8;

    [Tooltip("A replay download gives up after this many seconds without receiving data (the backend builds the whole file before sending it).")]
    public int downloadStallSeconds = 60;

    [Tooltip("Polling period of the live session, in seconds (the backend has no WebSocket yet).")]
    public float livePollSeconds = 5f;

    public string BaseUrl => (Application.isEditor ? editorBaseUrl : deviceBaseUrl).TrimEnd('/');

    public string AuthBaseUrl
    {
        get
        {
            string value = Application.isEditor ? editorAuthBaseUrl : deviceAuthBaseUrl;
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim().TrimEnd('/');
            var uri = new System.UriBuilder(BaseUrl) { Port = 3001, Path = "", Query = "", Fragment = "" };
            return uri.Uri.AbsoluteUri.TrimEnd('/');
        }
    }

    /// <summary>Backend id of <see cref="sessionKey"/> (ingestion ids are "provider:session:key"), null when unset.</summary>
    public string PinnedSessionId
    {
        get
        {
            string key = (sessionKey ?? "").Trim();
            if (key.Length == 0) return null;
            return key.Contains(":") ? key : "openf1:session:" + key;
        }
    }

    static ODApiConfig _instance;

    public static ODApiConfig Instance
    {
        get
        {
            if (_instance != null) return _instance;
            _instance = Resources.Load<ODApiConfig>("ODApiConfig");
            if (_instance == null) _instance = CreateInstance<ODApiConfig>();
            return _instance;
        }
    }
}
