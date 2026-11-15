using System;
using System.Collections;
using UnityEngine;

/// <summary>Headless self check: grab, aim and fire, then write the result to the player log.
/// Runs only when the build is started with -pitautotest.</summary>
public sealed class PitAutoTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pitautotest") < 0) return;
        var go = new GameObject("~PitAutoTest");
        DontDestroyOnLoad(go);
        go.AddComponent<PitAutoTest>();
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(3f);

        var gun = GameObject.Find("Shotgun");
        var rig = GameObject.Find("XR Origin (XR Rig)");
        PitManualGrab hand = null;
        foreach (var g in FindObjectsByType<PitManualGrab>(FindObjectsSortMode.None))
            if (g.name.Contains("Right")) hand = g;

        if (gun == null || hand == null || rig == null)
        {
            Debug.Log("[AutoTest] FAIL setup gun=" + (gun != null) + " hand=" + (hand != null) + " rig=" + (rig != null));
            Application.Quit();
            yield break;
        }

        var controller = gun.GetComponentInChildren<ShotgunController>(true);
        if (controller != null) controller.ForceLiveChamber(0);

        bool shotResolved = false, liveRound = false, hitTarget = false;
        if (controller != null)
            controller.ShotResolved += (live, hit) => { shotResolved = true; liveRound = live; hitTarget = hit; };

        hand.IgnoreInput = true;

        // the hand itself is driven by tracking, so move the rig to move the hand
        float offsetBefore = Vector3.Distance(hand.transform.position, gun.transform.position);
        hand.Grab();
        yield return null;
        yield return null;

        bool holding = hand.IsHolding;
        bool parented = gun.transform.IsChildOf(hand.transform);
        Vector3 gunBefore = gun.transform.position;

        rig.transform.position += new Vector3(0f, 0f, 0.30f);
        yield return null;
        yield return null;

        Vector3 gunAfter = gun.transform.position;
        float gunMoved = Vector3.Distance(gunBefore, gunAfter);
        float offsetAfter = Vector3.Distance(hand.transform.position, gun.transform.position);

        if (controller != null)
        {
            hand.FireOnce();
            float deadline = Time.time + 2f;
            while (!shotResolved && Time.time < deadline) yield return null;
        }

        bool aimHeld = Mathf.Abs(offsetAfter - offsetBefore) < 0.05f;
        bool follows = gunMoved > 0.2f;
        bool pass = holding && parented && follows && aimHeld && shotResolved;

        Debug.Log(string.Format(
            "[AutoTest] holding={0} parented={1} gunMoved={2:F3} offset {3:F3}->{4:F3} shotResolved={5} live={6} hit={7}",
            holding, parented, gunMoved, offsetBefore, offsetAfter, shotResolved, liveRound, hitTarget));
        Debug.Log("[AutoTest] RESULT=" + (pass ? "PASS" : "FAIL"));
        Application.Quit();
    }
}
