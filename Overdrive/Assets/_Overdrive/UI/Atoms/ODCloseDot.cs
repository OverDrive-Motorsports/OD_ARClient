/**
 ##
 ## OverDrive 2026
 ## All Technical rights reserved
 ##
 ## ODCloseDot - Close control beside a window bar, as on Horizon OS: a small
 ## light dot at rest that grows into a round glass button with a × while the
 ## ray or a finger is on it. The hit area is the whole button from the start,
 ## so the dot is as easy to point at as the full button. It can follow
 ## another control's visibility (Visibility: the window bar's), shrinking
 ## away while that one is hidden.
 ## Built in code (Create); it only draws and reports the click (Clicked).
 ##
 */

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using D = ODDesign;

public sealed class ODCloseDot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    /// <summary>Dot at rest against the full button (diameter), its colour, and the grow time.</summary>
    const float DotRatio = .38f, GrowSeconds = .14f;
    static readonly Color DotColour = new Color(1f, 1f, 1f, .62f);   // the window bar's rest white

    public event Action Clicked;
    /// <summary>Visibility to follow (0 hidden … 1 shown), e.g. the window bar's; null = always shown.</summary>
    public Func<float> Visibility;

    RectTransform _face;
    RoundedImage _dot;
    ODNavigationIcon _icon;
    bool _hovered;
    float _grow = -1f, _shown = 1f;

    /// <summary>
    /// Close dot of <paramref name="size"/> design px (the full button), left edge at <paramref name="x"/>,
    /// centred on <paramref name="y"/>; <paramref name="glass"/> styles the button's disc.
    /// </summary>
    public static ODCloseDot Create(Transform parent, string name, float x, float y, float size, Action<ODHomepageSurface> glass)
    {
        // Invisible hit area of the full button size.
        var hit = D.Fill(parent, name, x, y - size * .5f, size, size, new Color(1f, 1f, 1f, 0f), size * .5f);
        hit.raycastTarget = true;
        var dot = hit.gameObject.AddComponent<ODCloseDot>();

        // Face: the glass disc and its ×, scaled from dot size to full size.
        dot._face = D.Rect(hit.transform, "Face", 0f, 0f, size, size);
        dot._face.anchorMin = dot._face.anchorMax = dot._face.pivot = new Vector2(.5f, .5f);   // grows from its centre
        dot._face.anchoredPosition = Vector2.zero;
        var disc = dot._face.gameObject.AddComponent<ODHomepageSurface>();
        disc.color = Color.white;
        disc.raycastTarget = false;
        glass?.Invoke(disc);
        disc.cornerRadius = D.Px(size * .5f);
        disc.shadowSize = 6f;

        // The light dot lies over the face and fades as it grows.
        dot._dot = D.Fill(dot._face, "Dot", 0f, 0f, size, size, DotColour, size * .5f);
        dot._dot.raycastTarget = false;

        float iconPx = size * .42f;
        dot._icon = D.Rect(dot._face, "Icon", (size - iconPx) * .5f, (size - iconPx) * .5f, iconPx, iconPx).gameObject.AddComponent<ODNavigationIcon>();
        dot._icon.symbol = ODNavigationIcon.Symbol.Close;
        dot._icon.raycastTarget = false;

        dot.Apply(0f);
        return dot;
    }

    public void OnPointerEnter(PointerEventData e) => _hovered = true;
    public void OnPointerExit(PointerEventData e) => _hovered = false;
    public void OnPointerClick(PointerEventData e) => Clicked?.Invoke();

    void OnDisable()
    {
        _hovered = false;
        Apply(0f);
    }

    void Update()
    {
        float target = _hovered ? 1f : 0f, shown = Visibility != null ? Visibility() : 1f;
        if (Mathf.Approximately(_grow, target) && Mathf.Approximately(_shown, shown)) return;
        _shown = shown;
        Apply(Mathf.MoveTowards(_grow, target, ODTime.Delta / GrowSeconds));
    }

    /// <summary>0 = dot, 1 = full button with its ×; hidden (shrunk to nothing) as the followed control hides.</summary>
    void Apply(float grow)
    {
        _grow = grow;
        float k = ODRuntimeUI.EaseOutCubic(grow);
        float scale = Mathf.Lerp(DotRatio, 1f, k) * _shown;
        _face.localScale = new Vector3(scale, scale, 1f);
        _face.gameObject.SetActive(_shown > .001f);
        _dot.color = new Color(DotColour.r, DotColour.g, DotColour.b, DotColour.a * (1f - k) * _shown);
        _icon.color = new Color(1f, 1f, 1f, k * _shown);
    }
}
