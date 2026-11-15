using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;

/// <summary>
/// Grab, aim and fire without relying on XR Interaction Toolkit selection events.
/// Reads buttons from the Input System (real OpenXR devices and the XR Device Simulator both
/// appear there), falls back to the legacy XR device API, and finally to the keyboard so the
/// desktop build can be recorded with mouse and keyboard.
/// </summary>
public sealed class PitManualGrab : MonoBehaviour
{
    [SerializeField] private XRNode m_Node = XRNode.RightHand;
    [SerializeField] private float m_Reach = 0.62f;

    private ShotgunController m_Gun;
    private Transform m_Root;
    private static PitManualGrab s_Holder;
    private Rigidbody m_Body;
    private Behaviour m_GrabInteractable;
    private Transform m_Hand;

    private bool m_Held;
    private bool m_LastGrip;
    private Vector3 m_LocalPosition;
    private Quaternion m_LocalRotation;
    private float m_NextFire;
    private float m_NextLog;

    public void SetNode(XRNode node) => m_Node = node;
    public bool IsHolding => m_Held;

    /// <summary>Set by the self check so scripted grabbing is not undone by the input poll.</summary>
    [System.NonSerialized] public bool IgnoreInput;

    private void Start()
    {
        m_Hand = transform;

        var gun = GameObject.Find("Shotgun");
        if (gun == null) { Debug.LogWarning("[PitGrab] Shotgun not found"); return; }

        m_Root = gun.transform;
        m_Gun = gun.GetComponentInChildren<ShotgunController>(true);
        m_Body = gun.GetComponent<Rigidbody>();
        m_GrabInteractable = gun.GetComponent("XRGrabInteractable") as Behaviour;
        Debug.Log("[PitGrab] ready on " + name + " gun=" + (m_Gun != null) + " body=" + (m_Body != null));
    }

    private void Update()
    {
        if (m_Gun == null || IgnoreInput) return;
        if (!ReadInput(out bool grip, out bool trigger, out string source)) return;

        if (!m_Held && grip && !m_LastGrip)
        {
            float distance = Vector3.Distance(m_Hand.position, m_Root.position);
            // desktop keyboard control gets a longer reach so recording does not depend on
            // steering a simulated hand right onto the stock
            float reach = source.Contains("keyboard") ? 1.5f : m_Reach;
            if (distance <= reach) Grab();
            else Debug.Log("[PitGrab] out of reach distance=" + distance.ToString("F2") + " source=" + source);
        }
        else if (m_Held && !grip)
        {
            Release();
        }

        if (m_Held && trigger && Time.time >= m_NextFire)
        {
            m_NextFire = Time.time + 0.4f;
            m_Gun.Fire();
            Debug.Log("[PitGrab] fired via " + name);
        }

        if (Time.time >= m_NextLog && m_Held)
        {
            m_NextLog = Time.time + 5f;
            Debug.Log("[PitGrab] holding on " + name);
        }

        m_LastGrip = grip;
    }

    private bool ReadInput(out bool grip, out bool trigger, out string source)
    {
        grip = false;
        trigger = false;
        source = "none";

        foreach (var device in InputSystem.devices)
        {
            if (!(device is UnityEngine.InputSystem.XR.XRController)) continue;
            bool left = HasUsage(device, "LeftHand");
            bool right = HasUsage(device, "RightHand");
            if (m_Node == XRNode.LeftHand && !left) continue;
            if (m_Node == XRNode.RightHand && !right) continue;

            var gripButton = device.TryGetChildControl<ButtonControl>("gripPressed");
            var triggerButton = device.TryGetChildControl<ButtonControl>("triggerPressed");
            if (gripButton == null && triggerButton == null) continue;

            grip = gripButton != null && gripButton.isPressed;
            trigger = triggerButton != null && triggerButton.isPressed;
            source = device.layout;
            MergeKeyboard(ref grip, ref trigger, ref source);
            return true;
        }

        var xrDevice = InputDevices.GetDeviceAtXRNode(m_Node);
        if (xrDevice.isValid)
        {
            bool g = xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool gv) && gv;
            bool t = xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool tv) && tv;
            grip = g;
            trigger = t;
            source = "legacy";
            MergeKeyboard(ref grip, ref trigger, ref source);
            return true;
        }

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            grip = keyboard.gKey.isPressed;
            trigger = keyboard.fKey.isPressed;
            source = "keyboard";
            return true;
        }

        return false;
    }

    private void MergeKeyboard(ref bool grip, ref bool trigger, ref string source)
    {
        if (m_Node != XRNode.RightHand) return;
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.gKey.isPressed) { grip = true; source += "+G"; }
        if (keyboard.fKey.isPressed) { trigger = true; source += "+F"; }
    }

    private static bool HasUsage(UnityEngine.InputSystem.InputDevice device, string usage)
    {
        foreach (var u in device.usages)
            if (u.ToString() == usage) return true;
        return false;
    }

    public void Grab()
    {
        if (m_Held || m_Root == null) return;
        if (s_Holder != null && s_Holder != this) s_Holder.Release();
        s_Holder = this;
        m_Held = true;
        m_Root.SetParent(m_Hand, true);
        m_LocalPosition = m_Hand.InverseTransformPoint(m_Root.position);
        m_LocalRotation = Quaternion.Inverse(m_Hand.rotation) * m_Root.rotation;
        if (m_Body != null) m_Body.isKinematic = true;
        if (m_GrabInteractable != null) m_GrabInteractable.enabled = false;
        Debug.Log("[PitGrab] grabbed by " + name);
    }

    public void Release()
    {
        if (!m_Held || m_Gun == null) return;
        m_Held = false;
        if (s_Holder == this) s_Holder = null;
        m_Root.SetParent(null, true);
        if (m_Body != null) { m_Body.isKinematic = false; m_Body.linearVelocity = Vector3.zero; }
        if (m_GrabInteractable != null) m_GrabInteractable.enabled = true;
        Debug.Log("[PitGrab] released by " + name);
    }

    public void FireOnce()
    {
        if (m_Gun == null) return;
        m_Gun.Fire();
        Debug.Log("[PitGrab] fired via " + name);
    }

    private void LateUpdate()
    {
        if (!m_Held || m_Root == null) return;
        m_Root.SetPositionAndRotation(
            m_Hand.TransformPoint(m_LocalPosition),
            m_Hand.rotation * m_LocalRotation);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var rig = GameObject.Find("XR Origin (XR Rig)");
        if (rig == null) { Debug.LogWarning("[PitGrab] rig not found"); return; }
        Attach(rig.transform, "Left Controller", XRNode.LeftHand);
        Attach(rig.transform, "Right Controller", XRNode.RightHand);
    }

    private static void Attach(Transform rig, string controllerName, XRNode node)
    {
        Transform target = null;
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            if (t.name == controllerName) { target = t; break; }
        if (target == null) { Debug.LogWarning("[PitGrab] " + controllerName + " not found"); return; }
        if (target.GetComponent<PitManualGrab>() != null) return;
        var grab = target.gameObject.AddComponent<PitManualGrab>();
        grab.SetNode(node);
        Debug.Log("[PitGrab] attached to " + controllerName);
    }
}
