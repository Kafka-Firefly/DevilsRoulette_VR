using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Rebuilds the player rig and makes the shotgun a real grabbable interactable.</summary>
public static class PitRebuildRig
{
    private const string ScenePath = "Assets/Scenes/ThePit.unity";

    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 1. drop the old sample rig
        var oldRig = GameObject.Find("XR Origin (XR Rig)");
        if (oldRig != null)
        {
            Object.DestroyImmediate(oldRig);
            Debug.Log("[Rebuild] removed old XR Origin");
        }

        // 2. interaction manager
        if (Object.FindFirstObjectByType<XRInteractionManager>() == null)
        {
            var manager = new GameObject("XR Interaction Manager");
            manager.AddComponent<XRInteractionManager>();
            Debug.Log("[Rebuild] created XR Interaction Manager");
        }

        // 3. make the shotgun grabbable
        var gun = GameObject.Find("Shotgun");
        if (gun == null) { Debug.LogError("[Rebuild] Shotgun missing"); EditorApplication.Exit(1); return; }

        var body = gun.GetComponent<Rigidbody>();
        if (body == null) body = gun.AddComponent<Rigidbody>();
        body.mass = 2f;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        var grab = gun.GetComponent<XRGrabInteractable>();
        if (grab == null) grab = gun.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;

        // 4. player rig
        var player = new GameObject("Pit Player");
        player.transform.position = new Vector3(0f, 0f, 0.26f);

        var rig = player.AddComponent<PitPlayerRig>();

        var head = new GameObject("Head");
        head.transform.SetParent(player.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var camera = head.AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.nearClipPlane = 0.02f;
        camera.farClipPlane = 120f;
        camera.fieldOfView = 60f;
        camera.clearFlags = CameraClearFlags.Skybox;
        head.AddComponent<AudioListener>();
        if (head.GetComponent<UniversalAdditionalCameraData>() == null)
            head.AddComponent<UniversalAdditionalCameraData>();

        var serialized = new SerializedObject(rig);
        serialized.FindProperty("m_Head").objectReferenceValue = head.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        CreateHand(player.transform, "Left Hand", XRNode.LeftHand, false);
        CreateHand(player.transform, "Right Hand", XRNode.RightHand, true);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[Rebuild] done");
        EditorApplication.Exit(0);
    }

    private static void CreateHand(Transform parent, string name, XRNode node, bool isRight)
    {
        var hand = new GameObject(name);
        hand.transform.SetParent(parent, false);
        hand.transform.localPosition = new Vector3(isRight ? 0.22f : -0.22f, 1.0f, 0.35f);

        var collider = hand.AddComponent<SphereCollider>();
        collider.radius = 0.08f;
        collider.isTrigger = true;

        var interactor = hand.AddComponent<XRDirectInteractor>();
        interactor.allowHover = true;
        interactor.allowSelect = true;

        var script = hand.AddComponent<PitHand>();
        var serialized = new SerializedObject(script);
        serialized.FindProperty("m_Node").enumValueIndex = (int)node;
        serialized.FindProperty("m_IsRightHand").boolValue = isRight;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
