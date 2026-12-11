using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>Places authentication once from a tracked pose, and again only on tracking/recenter events.</summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class ODAuthWindowPlacement : MonoBehaviour
{
    public float distance = 1.15f;
    public float verticalOffset;
    public bool IsPlaced { get; private set; }

    const float SettleSeconds = .25f;
    readonly List<XRInputSubsystem> _subscribed = new List<XRInputSubsystem>();
    readonly List<XRInputSubsystem> _found = new List<XRInputSubsystem>();
    RectTransform _rect;
    CanvasGroup _visibility;
    Transform _head;
    OVRDisplay _display;
    bool _pending, _havePose, _wasTracked;
    float _notBefore, _stableSince, _nextBind;
    Vector3 _lastPosition;
    Quaternion _lastRotation;

    void Awake()
    {
        _rect = (RectTransform)transform;
        _visibility = GetComponent<CanvasGroup>();
        if (_visibility == null) _visibility = gameObject.AddComponent<CanvasGroup>();
    }

    void OnEnable()
    {
        IsPlaced = false;
        _wasTracked = false;
        SetVisible(false);
        OVRManager.HMDMounted += RequestRecenter;
        OVRManager.TrackingAcquired += RequestRecenter;
        BindTrackingSignals();
        RequestRecenter();
    }

    public void Configure(Transform preferredHead)
    {
        _head = preferredHead;
        RequestRecenter();
    }

    public void RequestRecenter()
    {
        if (!isActiveAndEnabled) return;
        _pending = true;
        _havePose = false;
        _notBefore = Time.unscaledTime + SettleSeconds;
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= _nextBind)
        {
            BindTrackingSignals();
            _nextBind = Time.unscaledTime + .5f;
        }
        Transform head = _head;
        if (head == null || !head.gameObject.activeInHierarchy)
            head = Camera.main != null ? Camera.main.transform : null;
        bool ready = head != null && HasTracking() && Finite(head.position) && Finite(head.forward);
        if (ready && !_wasTracked && IsPlaced) RequestRecenter();
        _wasTracked = ready;
        if (!_pending) return; // Normal head movement never moves an already placed window.
        if (!ready) { _havePose = false; return; }

        float now = Time.unscaledTime;
        if (!_havePose || (head.position - _lastPosition).sqrMagnitude > .03f * .03f ||
            Quaternion.Angle(head.rotation, _lastRotation) > 8f) _stableSince = now;
        _havePose = true;
        _lastPosition = head.position;
        _lastRotation = head.rotation;
        if (now < _notBefore || now - _stableSince < SettleSeconds) return;

        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < .0001f)
            forward = Vector3.ProjectOnPlane(head.up * (head.forward.y > 0 ? -1 : 1), Vector3.up);
        if (!Finite(forward) || forward.sqrMagnitude < .0001f) return;
        forward.Normalize();
        _rect.rotation = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 centre = head.position + forward * Mathf.Max(.5f, distance) + Vector3.up * verticalOffset;
        // The serialized login canvas has a top pivot, not a centre pivot.
        _rect.position += centre - _rect.TransformPoint(_rect.rect.center);
        var canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            var camera = head.GetComponent<Camera>();
            canvas.worldCamera = camera != null ? camera : Camera.main;
        }
        _pending = false;
        IsPlaced = true;
        SetVisible(true);
    }

    static bool HasTracking()
    {
        if (Application.isEditor) return true;
        var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        bool tracked;
        if (!device.isValid || !device.TryGetFeatureValue(CommonUsages.isTracked, out tracked) || !tracked) return false;
        InputTrackingState state;
        return !device.TryGetFeatureValue(CommonUsages.trackingState, out state) ||
            (state & (InputTrackingState.Position | InputTrackingState.Rotation)) ==
            (InputTrackingState.Position | InputTrackingState.Rotation);
    }

    static bool Finite(Vector3 value) =>
        !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
        !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
        !float.IsNaN(value.z) && !float.IsInfinity(value.z);

    void BindTrackingSignals()
    {
        _found.Clear();
        SubsystemManager.GetSubsystems(_found);
        for (int i = _subscribed.Count - 1; i >= 0; i--)
        {
            if (_found.Contains(_subscribed[i])) continue;
            _subscribed[i].trackingOriginUpdated -= TrackingOriginUpdated;
            _subscribed.RemoveAt(i);
        }
        foreach (var subsystem in _found)
        {
            if (_subscribed.Contains(subsystem)) continue;
            subsystem.trackingOriginUpdated += TrackingOriginUpdated;
            _subscribed.Add(subsystem);
        }
        var display = OVRManager.display;
        if (_display == display) return;
        if (_display != null) _display.RecenteredPose -= RequestRecenter;
        _display = display;
        if (_display != null) _display.RecenteredPose += RequestRecenter;
    }

    void TrackingOriginUpdated(XRInputSubsystem subsystem) => RequestRecenter();
    void OnApplicationPause(bool paused) { if (!paused) RequestRecenter(); }

    void SetVisible(bool visible)
    {
        _visibility.alpha = visible ? 1 : 0;
        _visibility.interactable = visible;
        _visibility.blocksRaycasts = visible;
    }

    void OnDisable()
    {
        OVRManager.HMDMounted -= RequestRecenter;
        OVRManager.TrackingAcquired -= RequestRecenter;
        if (_display != null) _display.RecenteredPose -= RequestRecenter;
        _display = null;
        foreach (var subsystem in _subscribed) subsystem.trackingOriginUpdated -= TrackingOriginUpdated;
        _subscribed.Clear();
        _pending = false;
        IsPlaced = false;
    }
}
