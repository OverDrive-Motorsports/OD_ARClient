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
    ODAuthWindowPlacement _placement;

    void Awake()
    {
        if (login != null)
        {
            login.Build();
            _placement = login.GetComponent<ODAuthWindowPlacement>();
            if (_placement == null) _placement = login.gameObject.AddComponent<ODAuthWindowPlacement>();
            _placement.Configure(launcher != null ? launcher.centerEyeAnchor : null);
        }
        Lock();
        if (login == null) { enabled = false; Debug.LogError("[Auth] Login window is not connected. Application remains locked."); return; }
        login.Submitted += Submit;
        login.GoogleSubmitted += SubmitGoogle;
        login.ModeChanged += AuthModeChanged;
        Application.deepLinkActivated += GoogleCallback;
        ODAuthService.Changed += SessionChanged;
        _busy = true;
        login.SetBusy(true, "Preparing sign-in…");
    }

    IEnumerator Start()
    {
        // Session restoration and tracked placement are independent; never place from an untracked timeout pose.
        yield return null;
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
        string validation = login.ValidationError();
        if (validation != null)
        {
            login.SetBusy(false, validation); login.message.color = ODDesign.Destructive;
            return;
        }
        _busy = true;
        string email = login.email.text, password = login.password.text;
        bool registering = login.IsRegistering;
        login.SetBusy(true, registering ? "Creating your account…" : "Signing in…");
        try
        {
            if (registering) await ODAuthService.RegisterAsync(login.username.text, email, password);
            else await ODAuthService.LoginAsync(email, password);
        }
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

    void AuthModeChanged()
    {
        _createGoogleAccount = false;
        login.SetGoogleAccountCreation(false);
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
            string url = await ODAuthService.BeginGoogleAsync(login.IsRegistering || _createGoogleAccount);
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
            bool appearing = !login.gameObject.activeSelf;
            login.gameObject.SetActive(true);
            if (!_busy) { login.ClearPassword(); login.SetBusy(false, wasOpen ? "Your session ended. Please sign in again." : "Sign in to access Overdrive."); }
            if (_placement != null && (wasOpen || appearing || !_placement.IsPlaced)) _placement.RequestRecenter();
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
    void OnDestroy()
    {
        Application.deepLinkActivated -= GoogleCallback;
        ODAuthService.Changed -= SessionChanged;
        if (_googleActive) { ++_googleAttempt; ODAuthService.Logout(); }
        if (login != null) { login.Submitted -= Submit; login.GoogleSubmitted -= SubmitGoogle; login.ModeChanged -= AuthModeChanged; }
    }
}
