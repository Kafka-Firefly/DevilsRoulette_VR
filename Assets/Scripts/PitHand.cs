using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Moves one hand and drives a grab through the XR Interaction Toolkit.
/// Input is read directly so it does not depend on the toolkit's action wiring.
/// </summary>
[RequireComponent(typeof(XRDirectInteractor))]
public sealed class PitHand : MonoBehaviour
{
    [SerializeField] private XRNode m_Node = XRNode.RightHand;
    [SerializeField] private bool m_IsRightHand = true;
    [SerializeField] private float m_DesktopReach = 1.5f;
    [SerializeField] private float m_XrReach = 0.62f;

    private XRDirectInteractor m_Interactor;
    private XRGrabInteractable m_Gun;
    private ShotgunController m_Shotgun;
    private bool m_Holding;
    private bool m_LastGrip;
    private bool m_LastTrigger;
    private Transform m_Head;
    private Vector3 m_DesktopHome;

    public bool IsHolding => m_Holding;

    [System.NonSerialized] public bool IgnoreInput;

    private void Awake()
    {
        m_Interactor = GetComponent<XRDirectInteractor>();
    }

    private void Start()
    {
        var player = FindFirstObjectByType<PitPlayerRig>();
        m_Head = player != null ? player.Head : (Camera.main != null ? Camera.main.transform : transform);
        m_DesktopHome = new Vector3(m_IsRightHand ? 0.22f : -0.22f, -0.25f, 0.42f);

        var gun = GameObject.Find("Shotgun");
        if (gun != null)
        {
            m_Gun = gun.GetComponent<XRGrabInteractable>();
            m_Shotgun = gun.GetComponentInChildren<ShotgunController>(true);
        }

        Debug.Log("[PitHand] " + name + " gun=" + (m_Gun != null) + " interactor=" + (m_Interactor != null));
    }

    private void Update()
    {
        // Read controller poses whenever available, even if the head device has not
        // become valid yet (common while XR Simulation is starting).
        if (!TrackFromDevice()) FollowHead();

        if (IgnoreInput) return;
        if (!ReadInput(out bool grip, out bool trigger, out float reach)) return;

        if (!m_Holding && grip && !m_LastGrip) TryGrab(reach);
        else if (m_Holding && !grip) Release();

        if (m_Holding && trigger && !m_LastTrigger)
        {
            if (m_Shotgun != null) m_Shotgun.Fire();
            Debug.Log("[PitHand] fired by " + name);
        }

        m_LastGrip = grip;
        m_LastTrigger = trigger;
    }

    private bool TrackFromDevice()
    {
        var device = InputDevices.GetDeviceAtXRNode(m_Node);
        if (!device.isValid) return false;

        bool hasPosition = false;
        bool hasRotation = false;

        if (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 position))
        {
            transform.localPosition = position;
            hasPosition = true;
        }
        if (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion rotation))
        {
            transform.localRotation = rotation;
            hasRotation = true;
        }
        return hasPosition || hasRotation;
    }

    private void FollowHead()
    {
        transform.position = m_Head.TransformPoint(m_DesktopHome);
        transform.rotation = m_Head.rotation;
    }

    private bool ReadInput(out bool grip, out bool trigger, out float reach)
    {
        grip = false;
        trigger = false;
        reach = PitPlayerRig.XrActive ? m_XrReach : m_DesktopReach;

        foreach (var device in InputSystem.devices)
        {
            if (!(device is UnityEngine.InputSystem.XR.XRController)) continue;
            bool left = HasUsage(device, "LeftHand");
            bool right = HasUsage(device, "RightHand");
            if (m_IsRightHand ? !right : !left) continue;

            var g = device.TryGetChildControl<ButtonControl>("gripPressed");
            var t = device.TryGetChildControl<ButtonControl>("triggerPressed");
            var gv = device.TryGetChildControl<AxisControl>("grip");
            var tv = device.TryGetChildControl<AxisControl>("trigger");
            if (g == null && t == null && gv == null && tv == null) continue;

            grip = (g != null && g.isPressed) || (gv != null && gv.ReadValue() >= 0.65f);
            trigger = (t != null && t.isPressed) || (tv != null && tv.ReadValue() >= 0.65f);
            return true;
        }

        var xr = InputDevices.GetDeviceAtXRNode(m_Node);
        if (xr.isValid)
        {
            bool gripButton = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool gv) && gv;
            bool triggerButton = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool tv) && tv;
            bool gripValue = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float ga) && ga >= 0.65f;
            bool triggerValue = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float ta) && ta >= 0.65f;
            grip = gripButton || gripValue;
            trigger = triggerButton || triggerValue;
            return true;
        }

        var keyboard = Keyboard.current;
        if (keyboard != null && m_IsRightHand)
        {
            grip = keyboard.gKey.isPressed;
            var mouse = Mouse.current;
            trigger = keyboard.fKey.isPressed || (mouse != null && mouse.leftButton.isPressed);
            return true;
        }

        return false;
    }

    public void TryGrab(float reach)
    {
        if (m_Gun == null)
        {
            Debug.LogWarning("[PitHand] no grab interactable on Shotgun");
            return;
        }

        float distance = Vector3.Distance(transform.position, m_Gun.transform.position);
        if (distance > reach)
        {
            Debug.Log("[PitHand] out of reach " + distance.ToString("F2") + " on " + name);
            return;
        }

        m_Interactor.StartManualInteraction(m_Gun as IXRSelectInteractable);
        m_Holding = true;
        Debug.Log("[PitHand] grabbed by " + name);
    }

    private void Release()
    {
        if (!m_Holding) return;
        m_Holding = false;
        if (m_Interactor.hasSelection)
            m_Interactor.EndManualInteraction();
        Debug.Log("[PitHand] released by " + name);
    }

    private static bool HasUsage(UnityEngine.InputSystem.InputDevice device, string usage)
    {
        foreach (var u in device.usages)
            if (u.ToString() == usage) return true;
        return false;
    }
}
