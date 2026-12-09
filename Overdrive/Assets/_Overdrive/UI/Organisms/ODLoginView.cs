using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Minimal glass sign-in window. Meta owns the system keyboard, layout and surface mode.</summary>
public sealed class ODLoginView : MonoBehaviour
{
    public TMP_InputField email, password;
    public Button submit, google;
    public TextMeshProUGUI message;
    public event Action Submitted;
    public event Action GoogleSubmitted;
    bool _built;
    bool _createGoogleAccount;

    void OnEnable() => ODPassthroughBlur.Acquire(this);
    void OnDisable() { CloseKeyboard(); ODPassthroughBlur.Release(this); }

    public void Build()
    {
        if (_built) return;
        _built = true;
        if (email != null && password != null && submit != null && message != null)
        {
            BuildGoogleControls();
            Wire();
            return;
        }
        var surface = GetComponent<ODHomepageSurface>();
        if (surface == null) surface = gameObject.AddComponent<ODHomepageSurface>();
        ODChampionshipTheme.ApplyBackground(surface, ODChampionshipTheme.NeutralPalette);
        surface.raycastTarget = true;
        ODRuntimeUI.Text(transform, "Brand", "OVERDRIVE", 48, 34, 600, 40, 24, true);
        ODRuntimeUI.Fill(transform, "Accent", 48, 92, 40, 3, ODDesign.Gold, 1.5f);
        ODRuntimeUI.Text(transform, "Heading", "Sign in", 48, 116, 664, 60, 40, true);
        ODRuntimeUI.Text(transform, "Subtitle", "Your account. Your race weekend.", 48, 184, 664, 36, 20, color: ODDesign.Secondary);
        ODRuntimeUI.Text(transform, "EmailLabel", "EMAIL", 48, 240, 664, 24, 14, true, color: ODDesign.Secondary);
        email = Field("Email", "you@example.com", 270, false);
        ODRuntimeUI.Text(transform, "PasswordLabel", "PASSWORD", 48, 348, 664, 24, 14, true, color: ODDesign.Secondary);
        password = Field("Password", "Your password", 378, true);
        Button("RevealPassword", "Show", 622, 390, 78, 38);
        submit = Button("SignIn", "Sign in", 48, 478, 664, 64, primary: true);
        message = ODRuntimeUI.Text(transform, "Status", "Sign in to access Overdrive.", 48, 552, 664, 48, 17, color: ODDesign.Secondary);
        message.textWrappingMode = TextWrappingModes.Normal;
        message.overflowMode = TextOverflowModes.Overflow;
        BuildGoogleControls();
        Wire();
    }

    void BuildGoogleControls()
    {
        if (google == null) google = transform.Find("GoogleSignIn")?.GetComponent<Button>();
        if (google == null)
        {
            ODRuntimeUI.Fill(transform, "GoogleDividerLeft", 48, 565, 300, 1, ODDesign.Tertiary, 0);
            ODRuntimeUI.Text(transform, "GoogleDividerLabel", "OR", 348, 552, 64, 28, 14, centered: true, color: ODDesign.Secondary);
            ODRuntimeUI.Fill(transform, "GoogleDividerRight", 412, 565, 300, 1, ODDesign.Tertiary, 0);
            google = Button("GoogleSignIn", "Sign in with Google", 48, 590, 664, 64);
        }
        ((RectTransform)message.transform).anchoredPosition = new Vector2(48, -670);
    }

    void Wire()
    {
        // TMP opens Unity's TouchScreenKeyboard; Quest routes it to Meta's native overlay.
        ConfigureSystemInput(email, false);
        ConfigureSystemInput(password, true);
        var oldKeyboard = transform.Find("VRKeyboard");
        if (oldKeyboard != null)
        {
            oldKeyboard.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(oldKeyboard.gameObject); else DestroyImmediate(oldKeyboard.gameObject);
        }
        email.onSubmit.AddListener(_ => password.ActivateInputField());
        var reveal = transform.Find("RevealPassword").GetComponent<Button>();
        reveal.onClick.AddListener(() =>
        {
            bool hidden = password.contentType == TMP_InputField.ContentType.Password;
            password.contentType = hidden ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            password.ForceLabelUpdate();
            reveal.GetComponentInChildren<TextMeshProUGUI>().text = hidden ? "Hide" : "Show";
        });
        submit.onClick.AddListener(() => Submitted?.Invoke());
        google.onClick.AddListener(() => GoogleSubmitted?.Invoke());
        password.onSubmit.AddListener(_ => Submitted?.Invoke());
        SetCompactSize();
    }

    static void ConfigureSystemInput(TMP_InputField input, bool secret)
    {
        input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        // Default is the supported layout for Meta's system overlay (including email entry).
        input.keyboardType = TouchScreenKeyboardType.Default;
        // TMP's desktop Editor setters force these flags back to true. Saved scene fields
        // are configured by the Editor migration; Android must also enable them at runtime.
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
        input.fontAsset = text.font; input.pointSize = 22; input.lineType = TMP_InputField.LineType.SingleLine;
        input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        input.characterLimit = secret ? 256 : 254;
        ConfigureSystemInput(input, secret);
        input.customCaretColor = true; input.caretColor = Color.white;
        input.selectionColor = new Color(.5f, .7f, 1, .3f);
        plate.gameObject.SetActive(true);
        return input;
    }

    Button Button(string name, string label, float x, float y, float w, float h, bool primary = false, Transform parent = null)
    {
        var image = ODRuntimeUI.Fill(parent == null ? transform : parent, name, x, y, w, h, primary ? Color.white : ODDesign.ButtonFill, h * .5f);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image; button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colours = button.colors;
        colours.highlightedColor = new Color(1.18f, 1.18f, 1.18f); colours.pressedColor = new Color(.8f, .8f, .8f);
        button.colors = colours;
        ODRuntimeUI.Text(image.transform, "Label", label, 0, 0, w, h, primary ? 23 : 18, true, true, primary ? ODDesign.Ink : Color.white);
        return button;
    }

    void SetCompactSize()
    {
        var rect = (RectTransform)transform;
        rect.sizeDelta = new Vector2(760, 742);
        var clip = GetComponent<Oculus.Interaction.Surfaces.BoundsClipper>();
        if (clip != null) { clip.Position = new Vector3(rect.rect.center.x, rect.rect.center.y, 0); clip.Size = new Vector3(rect.rect.width, rect.rect.height, .01f); }
    }
    void CloseKeyboard()
    {
        if (email != null) email.DeactivateInputField();
        if (password != null) password.DeactivateInputField();
    }
    public void SetBusy(bool busy, string status)
    {
        email.interactable = password.interactable = submit.interactable = google.interactable = !busy;
        GoogleLabel(_createGoogleAccount ? "Create account with Google" : "Sign in with Google");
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
        GoogleLabel(createAccount ? "Create account with Google" : "Sign in with Google");
    }
    void GoogleLabel(string value) => google.GetComponentInChildren<TextMeshProUGUI>().text = value;
    public void ClearPassword()
    {
        password.text = ""; password.contentType = TMP_InputField.ContentType.Password; password.ForceLabelUpdate();
        var reveal = transform.Find("RevealPassword")?.GetComponentInChildren<TextMeshProUGUI>();
        if (reveal != null) reveal.text = "Show";
        CloseKeyboard();
    }
}
