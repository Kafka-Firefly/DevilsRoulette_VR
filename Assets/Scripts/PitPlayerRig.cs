using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>Minimal player rig: head pose from the XR device, or mouse and keyboard on desktop.</summary>
public sealed class PitPlayerRig : MonoBehaviour
{
    [SerializeField] private Transform m_Head;
    [SerializeField] private float m_MoveSpeed = 1.3f;
    [SerializeField] private float m_LookSensitivity = 0.12f;

    public static bool XrActive { get; private set; }
    public Transform Head => m_Head;

    private bool m_Looking;
    private float m_Yaw;
    private float m_Pitch;

    private void Start()
    {
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        XrActive = head.isValid;

        if (m_Head != null)
        {
            m_Head.localPosition = new Vector3(0f, XrActive ? 0f : 1.6f, 0f);
            m_Yaw = transform.eulerAngles.y;
        }

        Debug.Log("[PitRig] XR=" + XrActive);
    }

    private void Update()
    {
        // XR Simulation and some headsets report the head device a few frames after Start.
        // Re-check it so the rig can leave desktop mode once the runtime is ready.
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        XrActive = head.isValid;
        if (XrActive) TrackHead();
        else Desktop();
    }

    private void TrackHead()
    {
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!head.isValid || m_Head == null) return;

        if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 position))
            m_Head.localPosition = position;

        if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion rotation))
            m_Head.localRotation = rotation;
    }

    private void Desktop()
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse != null)
        {
            if (mouse.rightButton.wasPressedThisFrame) m_Looking = true;
            if (mouse.rightButton.wasReleasedThisFrame) m_Looking = false;

            if (m_Looking)
            {
                Vector2 delta = mouse.delta.ReadValue();
                m_Yaw += delta.x * m_LookSensitivity;
                m_Pitch = Mathf.Clamp(m_Pitch - delta.y * m_LookSensitivity, -80f, 80f);
                transform.rotation = Quaternion.Euler(0f, m_Yaw, 0f);
                if (m_Head != null) m_Head.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
            }
        }

        if (keyboard == null) return;

        Vector3 move = Vector3.zero;
        if (keyboard.wKey.isPressed) move += transform.forward;
        if (keyboard.sKey.isPressed) move -= transform.forward;
        if (keyboard.dKey.isPressed) move += transform.right;
        if (keyboard.aKey.isPressed) move -= transform.right;

        if (move.sqrMagnitude > 0.001f)
            transform.position += move.normalized * (m_MoveSpeed * Time.deltaTime);
    }
}
