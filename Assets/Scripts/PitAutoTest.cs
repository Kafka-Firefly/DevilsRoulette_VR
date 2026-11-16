using System;
using System.Collections;
using UnityEngine;

/// <summary>Self check for grab, aim and fire. Runs only with -pitautotest.</summary>
public sealed class PitAutoTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-pitautotest") < 0 && Array.IndexOf(args, "-pitkeytest") < 0) return;
        var go = new GameObject("~PitAutoTest");
        DontDestroyOnLoad(go);
        go.AddComponent<PitAutoTest>();
    }

    private IEnumerator KeyTest()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        PitHand hand = null;
        foreach (var h in FindObjectsByType<PitHand>(FindObjectsSortMode.None))
            if (h.name.Contains("Right")) hand = h;
        var gun = GameObject.Find("Shotgun");
        Debug.Log("[KeyTest] keyboard=" + (keyboard != null) + " hand=" + (hand != null) + " gun=" + (gun != null));
        if (keyboard == null || hand == null) { Application.Quit(); yield break; }

        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
            new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.G));
        UnityEngine.InputSystem.InputSystem.Update();
        yield return null;
        yield return new WaitForSeconds(0.3f);
        bool grabbed = hand.IsHolding;

        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
            new UnityEngine.InputSystem.LowLevel.KeyboardState());
        UnityEngine.InputSystem.InputSystem.Update();
        yield return null;
        yield return new WaitForSeconds(0.2f);
        bool released = !hand.IsHolding;

        Debug.Log("[KeyTest] grabbed=" + grabbed + " released=" + released);
        Debug.Log("[KeyTest] RESULT=" + (grabbed && released ? "PASS" : "FAIL"));
        Application.Quit();
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(3f);

        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pitkeytest") >= 0)
        {
            yield return KeyTest();
            yield break;
        }

        var gun = GameObject.Find("Shotgun");
        var player = GameObject.Find("Pit Player");
        PitHand hand = null;
        foreach (var h in FindObjectsByType<PitHand>(FindObjectsSortMode.None))
            if (h.name.Contains("Right")) hand = h;

        if (gun == null || hand == null || player == null)
        {
            Debug.Log("[AutoTest] FAIL setup gun=" + (gun != null) + " hand=" + (hand != null) + " player=" + (player != null));
            Application.Quit();
            yield break;
        }

        var controller = gun.GetComponentInChildren<ShotgunController>(true);
        if (controller != null) controller.ForceLiveChamber(0);

        bool shotResolved = false, liveRound = false, hitTarget = false;
        if (controller != null)
            controller.ShotResolved += (live, hit) => { shotResolved = true; liveRound = live; hitTarget = hit; };

        hand.IgnoreInput = true;
        float offsetBefore = Vector3.Distance(hand.transform.position, gun.transform.position);
        hand.TryGrab(999f);
        yield return null;
        yield return new WaitForSeconds(0.2f);

        bool holding = hand.IsHolding;
        Vector3 gunBefore = gun.transform.position;

        player.transform.position += new Vector3(0f, 0f, 0.30f);
        yield return new WaitForSeconds(0.3f);

        float gunMoved = Vector3.Distance(gunBefore, gun.transform.position);
        float offsetAfter = Vector3.Distance(hand.transform.position, gun.transform.position);

        if (controller != null)
        {
            controller.Fire();
            float deadline = Time.time + 2f;
            while (!shotResolved && Time.time < deadline) yield return null;
        }

        bool follows = gunMoved > 0.2f;
        bool pass = holding && follows && shotResolved;

        Debug.Log(string.Format(
            "[AutoTest] holding={0} gunMoved={1:F3} offset {2:F3}->{3:F3} shotResolved={4} live={5} hit={6}",
            holding, gunMoved, offsetBefore, offsetAfter, shotResolved, liveRound, hitTarget));
        Debug.Log("[AutoTest] RESULT=" + (pass ? "PASS" : "FAIL"));
        Application.Quit();
    }
}
