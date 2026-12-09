using System.Collections;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>Fail-closed entry point. Protected windows never activate before a backend-validated session.</summary>
[DefaultExecutionOrder(-10000)]
public sealed class ODAuthGate : MonoBehaviour
{
    public ODLoginView login;
    public GameObject[] protectedWindows;
    public AppLauncher launcher;
    public LeftWristNavigation wrist;
    public OverdriveMainMenu menu;
    bool _busy, _open;
    bool _googleActive, _googleWaiting, _googleHandling, _createGoogleAccount;
    int _googleAttempt;

    void Awake()
    {
        if (login != null) login.Build();
        Lock();
        if (login == null) { enabled = false; Debug.LogError("[Auth] Login window is not connected. Application remains locked."); return; }
        login.Submitted += Submit;
        login.GoogleSubmitted += SubmitGoogle;
        Application.deepLinkActivated += GoogleCallback;
        ODAuthService.Changed += SessionChanged;
        _busy = true;
        login.SetBusy(true, "Preparing sign-in…");
    }

    IEnumerator Start()
    {
        // Tracking may settle after the first frame; use the same front-facing placement as the app.
        float elapsed = 0;
        while (elapsed < 5)
        {
            bool tracked;
            bool ready = Application.isEditor || (UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head)
                .TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out tracked) && tracked);
            if (Camera.main != null && ready) break;
            elapsed += Time.unscaledDeltaTime; yield return null;
        }
        yield return new WaitForSecondsRealtime(.4f);
        PlaceLogin();
        _ = Restore();
    }

    async Task Restore()
    {
        _busy = true; login.SetBusy(true, "Checking your session…");
        await ODAuthService.RestoreAsync();
        if (this == null || login == null) return;
        _busy = false;
        if (!ODAuthService.IsAuthenticated) login.SetBusy(false, "Sign in to access Overdrive.");
    }

    async void Submit()
    {
        if (_busy) return;
        _busy = true;
        string email = login.email.text, password = login.password.text;
        login.SetBusy(true, "Signing in…");
        try { await ODAuthService.LoginAsync(email, password); }
        catch (System.Exception error)
        {
            if (this == null || login == null) return;
            login.SetBusy(false, error.Message); login.message.color = ODDesign.Destructive;
        }
        finally
        {
            password = null; _busy = false;
            if (login != null)
            {
                login.ClearPassword();
                if (!ODAuthService.IsAuthenticated)
                {
                    string status = login.message.text; var colour = login.message.color;
                    login.SetBusy(false, status); login.message.color = colour;
                }
            }
        }
    }

    async void SubmitGoogle()
    {
        if (_googleActive) { CancelGoogle("Google sign-in cancelled."); return; }
        if (_busy) return;
        int attempt = ++_googleAttempt;
        _busy = _googleActive = true;
        login.ClearPassword(); login.SetBusy(true, "Preparing Google sign-in…");
        try
        {
            string url = await ODAuthService.BeginGoogleAsync(_createGoogleAccount);
            if (this == null || attempt != _googleAttempt) return;
            _googleWaiting = true;
            login.SetGoogleWaiting();
            Application.OpenURL(url);
        }
        catch (System.Exception error)
        {
            if (this == null || attempt != _googleAttempt) return;
            CancelGoogle(error.Message);
            login.message.color = ODDesign.Destructive;
        }
    }

    async void GoogleCallback(string url)
    {
        if (!_googleActive || _googleHandling || !ODAuthService.IsGoogleCallback(url)) return;
        int attempt = _googleAttempt;
        _googleHandling = true; _googleWaiting = false;
        login.SetBusy(true, "Completing Google sign-in…");
        string errorMessage = null;
        try
        {
            if (!await ODAuthService.CompleteGoogleAsync(url)) errorMessage = "Start Google sign-in again.";
            _createGoogleAccount = false;
        }
        catch (ODGoogleAccountNotLinkedException error) { _createGoogleAccount = true; errorMessage = error.Message; }
        catch (System.Exception error) { _createGoogleAccount = false; errorMessage = error.Message; }
        finally
        {
            if (this != null && attempt == _googleAttempt)
            {
                _busy = _googleActive = _googleWaiting = _googleHandling = false;
                login.SetGoogleAccountCreation(_createGoogleAccount);
                if (!ODAuthService.IsAuthenticated)
                {
                    ODAuthService.Logout();
                    login.SetBusy(false, errorMessage ?? "Sign in to access Overdrive.");
                    if (errorMessage != null) login.message.color = ODDesign.Destructive;
                }
            }
        }
    }

    void Update()
    {
        if (_googleWaiting && !ODAuthService.GoogleSignInPending) CancelGoogle("Google sign-in expired. Please start again.");
    }

    void CancelGoogle(string status)
    {
        ++_googleAttempt;
        _busy = _googleActive = _googleWaiting = _googleHandling = false;
        ODAuthService.Logout();
        if (login != null) { login.SetGoogleAccountCreation(_createGoogleAccount); login.SetBusy(false, status); }
    }

    void SessionChanged()
    {
        if (ODAuthService.IsAuthenticated) Unlock();
        else Lock();
    }
    void Lock()
    {
        bool wasOpen = _open; _open = false;
        if (wrist != null) wrist.enabled = false;
        if (protectedWindows != null) foreach (var window in protectedWindows) if (window != null) window.SetActive(false);
        if (login != null)
        {
            login.gameObject.SetActive(true);
            if (!_busy) { login.ClearPassword(); login.SetBusy(false, wasOpen ? "Your session ended. Please sign in again." : "Sign in to access Overdrive."); }
            PlaceLogin();
        }
    }
    void Unlock()
    {
        if (_open) return;
        _open = true;
        login.ClearPassword(); login.gameObject.SetActive(false);
        if (launcher != null && launcher.menuCanvas != null) launcher.menuCanvas.gameObject.SetActive(true);
        var group = launcher != null && launcher.menuCanvas != null ? launcher.menuCanvas.GetComponent<CanvasGroup>() : null;
        if (group != null) group.alpha = 1;
        if (menu != null) menu.ShowHomepage();
        if (launcher != null) launcher.SnapMenuInFront();
        if (wrist != null) wrist.enabled = true;
    }
    void PlaceLogin()
    {
        var head = launcher != null ? launcher.centerEyeAnchor : null;
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (head == null || login == null) return;
        Vector3 forward = head.forward; forward.y = 0;
        if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
        forward.Normalize();
        // Keep the compact form anchored while Meta displays its separate system keyboard.
        login.transform.SetPositionAndRotation(head.position + forward * 1.15f + Vector3.up * .27f, Quaternion.LookRotation(forward, Vector3.up));
    }
    void OnDestroy()
    {
        Application.deepLinkActivated -= GoogleCallback;
        ODAuthService.Changed -= SessionChanged;
        if (_googleActive) { ++_googleAttempt; ODAuthService.Logout(); }
        if (login != null) { login.Submitted -= Submit; login.GoogleSubmitted -= SubmitGoogle; }
    }
}
