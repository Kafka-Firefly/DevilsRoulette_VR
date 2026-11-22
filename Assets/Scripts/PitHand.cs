using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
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
    private Transform m_GripAnchor;
    private Transform m_GunOriginalParent;
    private Rigidbody m_GunBody;
    private bool m_ManualAttach;
    private bool m_PreviousGravity;
    private bool m_PreviousKinematic;

    public bool IsHolding => m_Holding;

    [System.NonSerialized] public bool IgnoreInput;

    private void Awake()
    {
        m_Interactor = GetComponent<XRDirectInteractor>();
        if (m_Interactor != null && m_Interactor.interactionManager == null)
            m_Interactor.interactionManager = FindFirstObjectByType<XRInteractionManager>();
    }

    private void Start()
    {
        var player = FindFirstObjectByType<PitPlayerRig>();
        m_Head = player != null ? player.Head : (Camera.main != null ? Camera.main.transform : transform);
        m_DesktopHome = new Vector3(m_IsRightHand ? 0.22f : -0.22f, -0.25f, 0.42f);
        CreateVisibleController();

        var gun = GameObject.Find("Shotgun");
        if (gun != null)
        {
            m_Gun = gun.GetComponent<XRGrabInteractable>();
            m_Shotgun = gun.GetComponentInChildren<ShotgunController>(true);
            m_GunBody = gun.GetComponent<Rigidbody>();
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
            if (m_Shotgun != null) m_Shotgun.FireFromInteractor(m_Interactor);
            Debug.Log("[PitHand] fired by " + name);
        }

        m_LastGrip = grip;
        m_LastTrigger = trigger;
    }

    private bool TrackFromDevice()
    {
        foreach (var inputDevice in InputSystem.devices)
        {
            if (!(inputDevice is UnityEngine.InputSystem.XR.XRController) ||
                !HasUsage(inputDevice, m_IsRightHand ? "RightHand" : "LeftHand"))
                continue;

            var positionControl = inputDevice.TryGetChildControl<Vector3Control>("devicePosition");
            var rotationControl = inputDevice.TryGetChildControl<QuaternionControl>("deviceRotation");
            bool hasPose = false;
            if (positionControl != null)
            {
                transform.localPosition = positionControl.ReadValue();
                hasPose = true;
            }
            if (rotationControl != null)
            {
                transform.localRotation = rotationControl.ReadValue();
                hasPose = true;
            }
            if (hasPose) return true;
        }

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
        bool hasInputDevice = false;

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

            hasInputDevice = true;
            grip |= (g != null && g.isPressed) || (gv != null && gv.ReadValue() >= 0.35f);
            trigger |= (t != null && t.isPressed) || (tv != null && tv.ReadValue() >= 0.35f);
        }

        var xr = InputDevices.GetDeviceAtXRNode(m_Node);
        if (xr.isValid)
        {
            hasInputDevice = true;
            bool gripButton = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool gv) && gv;
            bool triggerButton = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool tv) && tv;
            bool gripValue = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float ga) && ga >= 0.35f;
            bool triggerValue = xr.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float ta) && ta >= 0.35f;
            grip |= gripButton || gripValue;
            trigger |= triggerButton || triggerValue;
        }

        if (hasInputDevice)
            return true;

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

        float distance = DistanceToGunCollider();
        if (distance > reach)
        {
            Debug.Log("[PitHand] out of reach surface=" + distance.ToString("F2") +
                "m limit=" + reach.ToString("F2") + "m hand=" + transform.position.ToString("F2") +
                " gun=" + m_Gun.transform.position.ToString("F2") + " on " + name);
            return;
        }

        m_GunOriginalParent = m_Gun.transform.parent;
        if (m_GunBody != null)
        {
            m_PreviousGravity = m_GunBody.useGravity;
            m_PreviousKinematic = m_GunBody.isKinematic;
        }

        if (m_Interactor != null && m_Interactor.interactionManager != null)
            m_Interactor.StartManualInteraction(m_Gun as IXRSelectInteractable);

        if (m_Interactor == null || !m_Interactor.IsSelecting(m_Gun))
        {
            AttachGunDirectly();
            m_ManualAttach = true;
            Debug.Log("[PitHand] direct attach fallback active on " + name);
        }
        else
        {
            m_ManualAttach = false;
        }

        m_Holding = true;
        m_Shotgun?.NotifyManualGrab();
        Debug.Log("[PitHand] grab confirmed by " + name + " mode=" + (m_ManualAttach ? "direct" : "XRI"));
    }

    private void AttachGunDirectly()
    {
        if (m_GripAnchor == null) CreateVisibleController();
        if (m_GunBody != null)
        {
            m_GunBody.linearVelocity = Vector3.zero;
            m_GunBody.angularVelocity = Vector3.zero;
            m_GunBody.useGravity = false;
            m_GunBody.isKinematic = true;
        }

        Transform attach = m_Gun.transform.Find("Attach");
        Vector3 attachPosition = attach != null ? attach.localPosition : new Vector3(0f, -0.09f, -0.12f);
        Quaternion attachRotation = attach != null ? attach.localRotation : Quaternion.identity;
        m_Gun.transform.SetParent(m_GripAnchor, false);
        m_Gun.transform.localRotation = Quaternion.Inverse(attachRotation);
        m_Gun.transform.localPosition = -(m_Gun.transform.localRotation * attachPosition);
    }

    private float DistanceToGunCollider()
    {
        float closest = float.PositiveInfinity;
        var colliders = m_Gun.GetComponentsInChildren<Collider>(true);
        foreach (var targetCollider in colliders)
        {
            if (targetCollider == null || !targetCollider.enabled || targetCollider.isTrigger) continue;
            Vector3 point = targetCollider.ClosestPoint(transform.position);
            closest = Mathf.Min(closest, Vector3.Distance(transform.position, point));
        }
        // Keep a predictable fallback for a malformed interactable with no collider.
        return float.IsPositiveInfinity(closest)
            ? Vector3.Distance(transform.position, m_Gun.transform.position)
            : closest;
    }

    private void Release()
    {
        if (!m_Holding) return;
        m_Holding = false;
        if (m_ManualAttach)
        {
            m_Gun.transform.SetParent(m_GunOriginalParent, true);
            if (m_GunBody != null)
            {
                m_GunBody.isKinematic = m_PreviousKinematic;
                m_GunBody.useGravity = m_PreviousGravity;
            }
            m_ManualAttach = false;
        }
        else if (m_Interactor != null && m_Interactor.hasSelection)
        {
            m_Interactor.EndManualInteraction();
        }
        Debug.Log("[PitHand] released by " + name);
    }

    private void CreateVisibleController()
    {
        var existing = transform.Find("Visible Controller");
        if (existing != null)
        {
            m_GripAnchor = existing.Find("Grip Anchor");
            return;
        }

        var root = new GameObject("Visible Controller").transform;
        root.SetParent(transform, false);
        var dark = MakeRuntimeMaterial(new Color(0.075f, 0.09f, 0.105f));
        var body = MakeRuntimeMaterial(new Color(0.19f, 0.23f, 0.25f));
        var accent = MakeRuntimeMaterial(m_IsRightHand
            ? new Color(0.12f, 0.72f, 0.92f)
            : new Color(0.96f, 0.57f, 0.16f));

        AddPrimitive("Controller Handle", PrimitiveType.Capsule, root, new Vector3(0f, -0.035f, 0.015f),
            new Vector3(0.075f, 0.085f, 0.075f), Quaternion.Euler(8f, 0f, 0f), dark);
        AddPrimitive("Controller Halo", PrimitiveType.Sphere, root, new Vector3(0f, 0.015f, 0.085f),
            new Vector3(0.11f, 0.045f, 0.095f), Quaternion.identity, body);
        AddPrimitive("Controller Status", PrimitiveType.Sphere, root, new Vector3(0f, 0.041f, 0.095f),
            new Vector3(0.025f, 0.012f, 0.025f), Quaternion.identity, accent);
        AddPrimitive("Controller Trigger", PrimitiveType.Cube, root, new Vector3(0f, -0.009f, 0.073f),
            new Vector3(0.033f, 0.018f, 0.047f), Quaternion.Euler(18f, 0f, 0f), accent);
        AddPrimitive("Controller Grip Button", PrimitiveType.Sphere, root, new Vector3(m_IsRightHand ? 0.04f : -0.04f, -0.04f, 0.025f),
            new Vector3(0.022f, 0.026f, 0.035f), Quaternion.identity, accent);

        m_GripAnchor = new GameObject("Grip Anchor").transform;
        m_GripAnchor.SetParent(root, false);
        m_GripAnchor.localPosition = new Vector3(0f, -0.045f, 0.105f);
        m_GripAnchor.localRotation = Quaternion.identity;
    }

    private static void AddPrimitive(string objectName, PrimitiveType type, Transform parent,
        Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = objectName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localRotation = localRotation;
        var collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    private static Material MakeRuntimeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        var material = new Material(shader) { color = color };
        return material;
    }

    private static bool HasUsage(UnityEngine.InputSystem.InputDevice device, string usage)
    {
        foreach (var u in device.usages)
            if (u.ToString() == usage) return true;
        return false;
    }
}
