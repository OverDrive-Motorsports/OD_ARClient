using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Sign-in and registration form. Text entry belongs to Meta's native system keyboard.</summary>
public sealed class ODLoginView : MonoBehaviour
{
    public TMP_InputField email, password, username, confirmPassword;
    public Button submit, google, switchMode;
    public TextMeshProUGUI message;
    public event Action Submitted;
    public event Action GoogleSubmitted;
    public event Action ModeChanged;
    public bool IsRegistering { get; private set; }

    bool _built, _busy, _createGoogleAccount, _passwordVisible;
    TMP_InputField _pendingFocus;
    int _focusFrame, _pendingCaret = -1;

    void OnEnable() => ODPassthroughBlur.Acquire(this);
    void OnDisable() { CloseKeyboard(); ODPassthroughBlur.Release(this); }

    public void Build()
    {
        if (_built) return;
        _built = true;
        if (email == null || password == null || submit == null || message == null)
        {
            var surface = GetComponent<ODHomepageSurface>();
            if (surface == null) surface = gameObject.AddComponent<ODHomepageSurface>();
            ODChampionshipTheme.ApplyBackground(surface, ODChampionshipTheme.NeutralPalette);
            surface.raycastTarget = true;
            ODRuntimeUI.Text(transform, "Brand", "OVERDRIVE", 48, 34, 600, 40, 24, true);
            ODRuntimeUI.Fill(transform, "Accent", 48, 92, 40, 3, ODDesign.Gold, 1.5f);
            ODRuntimeUI.Text(transform, "Heading", "Sign in", 48, 116, 664, 60, 40, true);
            ODRuntimeUI.Text(transform, "Subtitle", "", 48, 184, 664, 36, 20, color: ODDesign.Secondary);
            ODRuntimeUI.Text(transform, "EmailLabel", "EMAIL", 48, 240, 664, 24, 14, true, color: ODDesign.Secondary);
            email = Field("Email", "you@example.com", 270, false);
            ODRuntimeUI.Text(transform, "PasswordLabel", "PASSWORD", 48, 348, 664, 24, 14, true, color: ODDesign.Secondary);
            password = Field("Password", "Your password", 378, true);
            MakeButton("RevealPassword", "Show", 622, 390, 78, 38);
            submit = MakeButton("SignIn", "Sign in", 48, 478, 664, 64, true);
            message = ODRuntimeUI.Text(transform, "Status", "", 48, 742, 664, 56, 17, color: ODDesign.Secondary);
        }
        message.textWrappingMode = TextWrappingModes.Normal;
        message.overflowMode = TextOverflowModes.Overflow;

        if (username == null)
        {
            ODRuntimeUI.Text(transform, "UsernameLabel", "USERNAME", 48, 240, 664, 24, 14, true, color: ODDesign.Secondary);
            username = Field("Username", "Your name", 270, false);
            username.characterLimit = 50;
        }
        if (confirmPassword == null)
        {
            ODRuntimeUI.Text(transform, "ConfirmPasswordLabel", "CONFIRM PASSWORD", 48, 552, 664, 24, 14, true, color: ODDesign.Secondary);
            confirmPassword = Field("ConfirmPassword", "Repeat your password", 580, true);
        }
        if (switchMode == null) switchMode = MakeButton("SwitchAuthMode", "", 48, 558, 664, 42);
        if (google == null) google = transform.Find("GoogleSignIn")?.GetComponent<Button>();
        if (google == null)
        {
            ODRuntimeUI.Fill(transform, "GoogleDividerLeft", 48, 630, 300, 1, ODDesign.Tertiary, 0);
            ODRuntimeUI.Text(transform, "GoogleDividerLabel", "OR", 348, 617, 64, 28, 14, centered: true, color: ODDesign.Secondary);
            ODRuntimeUI.Fill(transform, "GoogleDividerRight", 412, 630, 300, 1, ODDesign.Tertiary, 0);
            google = MakeButton("GoogleSignIn", "", 48, 654, 664, 64);
        }
        var oldKeyboard = transform.Find("VRKeyboard");
        if (oldKeyboard != null)
        {
            oldKeyboard.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(oldKeyboard.gameObject); else DestroyImmediate(oldKeyboard.gameObject);
        }
        ConfigureSystemInput(username, false);
        ConfigureSystemInput(email, false);
        ConfigureSystemInput(password, true);
        ConfigureSystemInput(confirmPassword, true);
        username.onSubmit.AddListener(_ => ScheduleFocus(email));
        email.onSubmit.AddListener(_ => ScheduleFocus(password));
        password.onSubmit.AddListener(_ => { if (IsRegistering) ScheduleFocus(confirmPassword); else RequestSubmit(); });
        confirmPassword.onSubmit.AddListener(_ => RequestSubmit());
        submit.onClick.AddListener(RequestSubmit);
        google.onClick.AddListener(() => GoogleSubmitted?.Invoke());
        switchMode.onClick.AddListener(() => SetRegistrationMode(!IsRegistering));
        var reveal = transform.Find("RevealPassword")?.GetComponent<Button>();
        if (reveal != null) reveal.onClick.AddListener(TogglePassword);
        SetRegistrationMode(false);
    }

    public void SetRegistrationMode(bool registering)
    {
        if (_busy) return;
        bool changed = IsRegistering != registering;
        CloseKeyboard();
        var rect = (RectTransform)transform;
        Vector3 centre = rect.TransformPoint(rect.rect.center);
        IsRegistering = registering;
        _createGoogleAccount = false;
        ClearPassword();
        username.gameObject.SetActive(registering);
        confirmPassword.gameObject.SetActive(registering);
        transform.Find("UsernameLabel").gameObject.SetActive(registering);
        transform.Find("ConfirmPasswordLabel").gameObject.SetActive(registering);
        Label("Heading", registering ? "Create account" : "Sign in");
        Label("Subtitle", registering ? "Your account. Your race weekend." : "Welcome back to Overdrive.");
        Label("PasswordLabel", registering ? "PASSWORD · 8+ CHARACTERS" : "PASSWORD");
        LabelOn(submit, registering ? "Create account" : "Sign in");
        LabelOn(switchMode, registering ? "Already have an account? Sign in" : "New to Overdrive? Create account");
        Place("UsernameLabel", 240); Place(username.name, 270);
        Place("EmailLabel", registering ? 348 : 240);
        Place(email.name, registering ? 378 : 270);
        Place("PasswordLabel", registering ? 456 : 348);
        Place(password.name, registering ? 486 : 378);
        Place("RevealPassword", registering ? 498 : 390);
        Place("ConfirmPasswordLabel", 594); Place(confirmPassword.name, 624);
        Place(submit.name, registering ? 724 : 478);
        Place(switchMode.name, registering ? 804 : 558);
        Place("GoogleDividerLeft", registering ? 876 : 630);
        Place("GoogleDividerRight", registering ? 876 : 630);
        Place("GoogleDividerLabel", registering ? 863 : 617);
        Place(google.name, registering ? 900 : 654);
        Place(message.name, registering ? 988 : 742);
        rect.sizeDelta = new Vector2(760, registering ? 1080 : 830);
        rect.position += centre - rect.TransformPoint(rect.rect.center);
        var clip = GetComponent<Oculus.Interaction.Surfaces.BoundsClipper>();
        if (clip != null) { clip.Position = new Vector3(rect.rect.center.x, rect.rect.center.y, 0); clip.Size = new Vector3(rect.rect.width, rect.rect.height, .01f); }
        SetBusy(false, registering ? "Create your Overdrive account to continue." : "Sign in to access Overdrive.");
        if (changed) ModeChanged?.Invoke();
    }

    public string ValidationError()
    {
        if (!IsRegistering)
            return string.IsNullOrWhiteSpace(email.text) || string.IsNullOrEmpty(password.text) ? "Enter your email and password." : null;
        string error = ODAuthService.RegistrationError(username.text, email.text, password.text);
        if (error != null) return error;
        return password.text != confirmPassword.text ? "Passwords do not match." : null;
    }

    void RequestSubmit()
    {
        if (_busy) return;
        CloseKeyboard();
        Submitted?.Invoke();
    }

    void ScheduleFocus(TMP_InputField input, int caret = -1)
    {
        if (_busy || !isActiveAndEnabled) return;
        _pendingFocus = input;
        _pendingCaret = caret;
        _focusFrame = Time.frameCount + 1;
    }

    void LateUpdate()
    {
        if (_pendingFocus == null || Time.frameCount < _focusFrame) return;
        var input = _pendingFocus;
        int caret = _pendingCaret;
        _pendingFocus = null;
        if (_busy || !input.isActiveAndEnabled || !input.interactable) return;
        // Let TMP finish closing the previous native keyboard before opening the next one.
        input.Select();
        input.ActivateInputField();
        if (caret >= 0) input.stringPosition = Mathf.Min(caret, input.text.Length);
    }

    void TogglePassword()
    {
        if (_busy) return;
        bool focused = password.isFocused;
        int caret = password.stringPosition;
        CommitKeyboard(password);
        if (focused) password.DeactivateInputField();
        _passwordVisible = !_passwordVisible;
        SetPasswordMask();
        if (focused) ScheduleFocus(password, caret);
    }

    void SetPasswordMask()
    {
        password.contentType = _passwordVisible ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
        password.keyboardType = TouchScreenKeyboardType.Default;
        password.ForceLabelUpdate();
        var reveal = transform.Find("RevealPassword")?.GetComponent<Button>();
        if (reveal != null) LabelOn(reveal, _passwordVisible ? "Hide" : "Show");
    }

    static void ConfigureSystemInput(TMP_InputField input, bool secret)
    {
        input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        // Meta's system overlay supports Default; EmailAddress/Name select unsupported layouts.
        input.keyboardType = TouchScreenKeyboardType.Default;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.richText = false;
        input.onFocusSelectAll = false;
        input.restoreOriginalTextOnEscape = false;
        if (!Application.isEditor)
        {
            input.shouldHideSoftKeyboard = false;
            input.shouldHideMobileInput = false;
        }
        input.shouldActivateOnSelect = true;
    }

    TMP_InputField Field(string name, string placeholder, float y, bool secret)
    {
        var plate = ODRuntimeUI.Fill(transform, name, 48, y, 664, 64, ODDesign.Recessed, 22);
        plate.raycastTarget = true;
        plate.gameObject.SetActive(false);
        var area = ODRuntimeUI.Rect(plate.transform, "TextArea", 22, 0, secret ? 536 : 620, 64);
        area.gameObject.AddComponent<RectMask2D>();
        var hint = ODRuntimeUI.Text(area, "Placeholder", placeholder, 0, 0, area.rect.width, 64, 22, color: ODDesign.Tertiary);
        var text = ODRuntimeUI.Text(area, "Value", "", 0, 0, area.rect.width, 64, 22);
        text.overflowMode = TextOverflowModes.Overflow;
        var input = plate.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = plate; input.textViewport = area; input.textComponent = text; input.placeholder = hint;
        input.fontAsset = text.font; input.pointSize = 22;
        input.characterLimit = secret ? 256 : 254;
        ConfigureSystemInput(input, secret);
        input.customCaretColor = true; input.caretColor = Color.white;
        input.selectionColor = new Color(.5f, .7f, 1, .3f);
        plate.gameObject.SetActive(true);
        return input;
    }

    Button MakeButton(string name, string label, float x, float y, float w, float h, bool primary = false)
    {
        var image = ODRuntimeUI.Fill(transform, name, x, y, w, h, primary ? Color.white : ODDesign.ButtonFill, h * .5f);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image; button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f); colors.pressedColor = new Color(.8f, .8f, .8f);
        button.colors = colors;
        ODRuntimeUI.Text(image.transform, "Label", label, 0, 0, w, h, primary ? 23 : 18, true, true, primary ? ODDesign.Ink : Color.white);
        return button;
    }

    void Place(string name, float y)
    {
        var rect = transform.Find(name) as RectTransform;
        if (rect != null) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
    }

    void Label(string name, string value)
    {
        var text = transform.Find(name)?.GetComponent<TextMeshProUGUI>();
        if (text != null) text.text = value;
    }

    static void LabelOn(Button button, string value) => button.GetComponentInChildren<TextMeshProUGUI>().text = value;

    void CloseKeyboard()
    {
        _pendingFocus = null;
        foreach (var input in new[] { username, email, password, confirmPassword })
            if (input != null) { CommitKeyboard(input); input.DeactivateInputField(); }
    }

    static void CommitKeyboard(TMP_InputField input)
    {
        // A button click can arrive before TMP's LateUpdate copies the final native keystroke.
        if (input.isFocused && !input.readOnly && input.touchScreenKeyboard != null)
            input.text = input.touchScreenKeyboard.text;
    }

    public void SetBusy(bool busy, string status)
    {
        _busy = busy;
        foreach (var input in new[] { username, email, password, confirmPassword }) input.interactable = !busy;
        submit.interactable = switchMode.interactable = !busy;
        // This same button cancels an active Google flow when the gate explicitly enables it.
        google.interactable = !busy;
        var reveal = transform.Find("RevealPassword")?.GetComponent<Button>();
        if (reveal != null) reveal.interactable = !busy;
        GoogleLabel(IsRegistering || _createGoogleAccount ? "Create account with Google" : "Sign in with Google");
        message.text = status; message.color = ODDesign.Secondary;
        if (busy) CloseKeyboard();
    }

    public void SetGoogleWaiting()
    {
        SetBusy(true, "Continue in your browser, then return to Overdrive.");
        google.interactable = true;
        GoogleLabel("Cancel Google sign-in");
    }

    public void SetGoogleAccountCreation(bool createAccount)
    {
        _createGoogleAccount = createAccount;
        GoogleLabel(IsRegistering || createAccount ? "Create account with Google" : "Sign in with Google");
    }

    void GoogleLabel(string value) => LabelOn(google, value);

    public void ClearPassword()
    {
        _pendingFocus = null;
        password.SetTextWithoutNotify("");
        if (confirmPassword != null) confirmPassword.SetTextWithoutNotify("");
        _passwordVisible = false;
        SetPasswordMask();
        CloseKeyboard();
    }
}
