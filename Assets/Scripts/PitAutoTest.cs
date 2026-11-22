using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Self check for grab, aim and fire. Runs only with -pitautotest.</summary>
public sealed class PitAutoTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-pitautotest") < 0 && Array.IndexOf(args, "-pitkeytest") < 0 &&
            Array.IndexOf(args, "-pitlosetest") < 0 && Array.IndexOf(args, "-pitroundtest") < 0 &&
            Array.IndexOf(args, "-pitdirecttest") < 0) return;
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

        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pitlosetest") >= 0)
        {
            yield return LoseTest();
            yield break;
        }

        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pitroundtest") >= 0)
        {
            yield return RoundTest();
            yield break;
        }

        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pitdirecttest") >= 0)
        {
            yield return DirectAttachTest();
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
        bool tracerVisible = gun.GetComponent<LineRenderer>() != null && gun.GetComponent<LineRenderer>().enabled;
        bool winVisible = HasDisplayMessage("YOU WIN");
        bool completed = controller != null && controller.GameComplete;
        bool pass = holding && follows && shotResolved && liveRound && hitTarget &&
                    completed && tracerVisible && winVisible;

        var directInteractor = hand.GetComponent<XRDirectInteractor>();
        if (directInteractor != null && directInteractor.hasSelection)
            directInteractor.EndManualInteraction();
        yield return null;
        hand.TryGrab(999f);
        yield return new WaitForSeconds(0.1f);
        bool replayReady = controller != null && !controller.GameComplete && HasDisplayMessage("NEW ROUND");
        pass &= replayReady;

        Debug.Log(string.Format(
            "[AutoTest] holding={0} gunMoved={1:F3} offset {2:F3}->{3:F3} shotResolved={4} live={5} hit={6} complete={7} tracer={8} winText={9} replay={10}",
            holding, gunMoved, offsetBefore, offsetAfter, shotResolved, liveRound, hitTarget,
            completed, tracerVisible, winVisible, replayReady));
        Debug.Log("[AutoTest] RESULT=" + (pass ? "PASS" : "FAIL"));
        Application.Quit();
    }

    private IEnumerator DirectAttachTest()
    {
        var gun = GameObject.Find("Shotgun");
        PitHand hand = null;
        foreach (var h in FindObjectsByType<PitHand>(FindObjectsSortMode.None))
            if (h.name.Contains("Right")) hand = h;

        var visual = gun != null ? gun.transform.Find("Rebuilt Gun Visual") : null;
        var controller = hand != null ? hand.transform.Find("Visible Controller") : null;
        var direct = hand != null ? hand.GetComponent<XRDirectInteractor>() : null;
        if (gun == null || hand == null || direct == null || visual == null || controller == null)
        {
            Debug.Log("[DirectTest] FAIL setup gun=" + (gun != null) + " hand=" + (hand != null) +
                " gunVisual=" + (visual != null) + " controllerVisual=" + (controller != null));
            Application.Quit();
            yield break;
        }

        // Exercise the independent fallback by removing the XRI manager before grabbing.
        direct.interactionManager = null;
        hand.IgnoreInput = true;
        hand.TryGrab(999f);
        yield return new WaitForFixedUpdate();

        bool attached = hand.IsHolding && gun.transform.parent != null &&
                        gun.transform.parent.name == "Grip Anchor";
        bool visibleGun = visual.GetComponentsInChildren<Renderer>(true).Length >= 8;
        bool visibleController = controller.GetComponentsInChildren<Renderer>(true).Length >= 4;
        Debug.Log("[DirectTest] attached=" + attached + " visibleGun=" + visibleGun +
            " visibleController=" + visibleController + " parent=" + (gun.transform.parent != null ? gun.transform.parent.name : "none"));
        Debug.Log("[DirectTest] RESULT=" + (attached && visibleGun && visibleController ? "PASS" : "FAIL"));
        Application.Quit();
    }

    private IEnumerator LoseTest()
    {
        var gun = GameObject.Find("Shotgun");
        var controller = gun != null ? gun.GetComponent<ShotgunController>() : null;
        if (gun == null || controller == null)
        {
            Debug.Log("[LoseTest] FAIL setup gun/controller missing");
            Application.Quit();
            yield break;
        }

        controller.ForceLiveChamber(0);
        gun.transform.rotation = gun.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
        bool shotResolved = false;
        bool hitTarget = true;
        controller.ShotResolved += (live, hit) => { shotResolved = live; hitTarget = hit; };
        controller.Fire();
        yield return null;

        bool tracerVisible = gun.GetComponent<LineRenderer>() != null && gun.GetComponent<LineRenderer>().enabled;
        bool loseVisible = HasDisplayMessage("YOU LOSE");
        bool pass = shotResolved && !hitTarget && controller.GameComplete && tracerVisible && loseVisible;
        Debug.Log(string.Format("[LoseTest] liveShot={0} hit={1} complete={2} tracer={3} loseText={4}",
            shotResolved, hitTarget, controller.GameComplete, tracerVisible, loseVisible));
        Debug.Log("[LoseTest] RESULT=" + (pass ? "PASS" : "FAIL"));
        Application.Quit();
    }

    private IEnumerator RoundTest()
    {
        var gun = GameObject.Find("Shotgun");
        var controller = gun != null ? gun.GetComponent<ShotgunController>() : null;
        if (gun == null || controller == null)
        {
            Debug.Log("[RoundTest] FAIL setup gun/controller missing");
            Application.Quit();
            yield break;
        }

        controller.ForceLiveChamber(1);
        int shots = 0;
        bool firstLive = true;
        bool secondLive = false;
        controller.ShotResolved += (live, hit) =>
        {
            shots++;
            if (shots == 1) firstLive = live;
            if (shots == 2) secondLive = live;
        };

        controller.Fire();
        bool emptyFeedback = HasDisplayMessage("EMPTY CHAMBER");
        LineRenderer tracer = gun.GetComponent<LineRenderer>();
        bool noTracerForEmpty = tracer == null || !tracer.enabled;
        bool stayedInRound = !controller.GameComplete;

        yield return new WaitForSeconds(0.1f);
        controller.Fire();
        bool liveFeedback = HasDisplayMessage("YOU WIN") || HasDisplayMessage("YOU LOSE");
        bool tracerForLive = tracer != null && tracer.enabled;
        bool complete = controller.GameComplete;
        bool pass = shots == 2 && !firstLive && secondLive && emptyFeedback && noTracerForEmpty &&
                    stayedInRound && liveFeedback && tracerForLive && complete;
        Debug.Log(string.Format("[RoundTest] shots={0} empty={1} emptyText={2} emptyTracer={3} inProgress={4} live={5} resultText={6} liveTracer={7} complete={8}",
            shots, !firstLive, emptyFeedback, noTracerForEmpty, stayedInRound, secondLive,
            liveFeedback, tracerForLive, complete));
        Debug.Log("[RoundTest] RESULT=" + (pass ? "PASS" : "FAIL"));
        Application.Quit();
    }

    private static bool HasDisplayMessage(string message)
    {
        foreach (TextMesh text in FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            if (text.text.Contains(message))
                return true;
        return false;
    }
}
