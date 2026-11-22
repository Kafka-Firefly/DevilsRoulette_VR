using UnityEngine;
using System.Collections;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Prototype trigger behavior for the six-chamber roulette shotgun.
/// XRI 3 calls this when the held interactable receives its Activate action.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public sealed class ShotgunController : MonoBehaviour
{
    private const int ProceduralSampleRate = 22050;
    private static AudioClip generatedLiveShot;
    private static AudioClip generatedClick;
    private static Material tracerMaterial;
    private static Material rebuiltMetal;
    private static Material rebuiltDarkMetal;
    private static Material rebuiltWood;
    private static Material rebuiltBrass;
    private static Material rebuiltAccent;

    [SerializeField] private Transform barrelTip;
    [SerializeField] private Transform playerHead;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip liveShotSound;
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField, Min(1)] private int chamberCount = 6;
    [SerializeField, Min(0)] private int liveRoundCount = 1;
    [SerializeField, Min(0.1f)] private float range = 20f;
    [SerializeField, Range(1f, 45f)] private float selfAimAngle = 12f;
    [SerializeField, Min(0.1f)] private float selfAimDistance = 2.5f;

    private XRGrabInteractable grabInteractable;
    private RouletteRoundDisplay roundDisplay;
    private bool[] chambers;
    private int chamberIndex;
    private int roundNumber = 1;
    private int targetHits;
    private bool gameStarted;
    private bool gameComplete;
    private LineRenderer bulletTracer;
    private Coroutine tracerRoutine;
    private float nextFireTime;

    public bool GameComplete => gameComplete;

    private void Awake()
    {
        Initialize();
    }

    /// <summary>Configures runtime state. Awake calls this; the demo capture calls it explicitly in Edit mode.</summary>
    public void Initialize()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        if (liveShotSound == null)
            liveShotSound = GetGeneratedLiveShot();
        if (clickSound == null)
            clickSound = GetGeneratedClick();
        if (playerHead == null && Camera.main != null)
            playerHead = Camera.main.transform;

        BuildFreshGunVisual();
        EnsureBulletTracer();

        roundDisplay = GetComponent<RouletteRoundDisplay>();
        if (roundDisplay == null)
            roundDisplay = gameObject.AddComponent<RouletteRoundDisplay>();

        ShuffleChambers();
        gameStarted = false;
        gameComplete = false;
        UpdateRoundDisplay("PICK UP TO START. HIT THE TARGET WHEN THE LIVE ROUND APPEARS.");
    }

    private void OnEnable()
    {
        grabInteractable.activated.AddListener(OnActivated);
        grabInteractable.selectEntered.AddListener(OnGrabbed);
    }

    private void OnDisable()
    {
        if (grabInteractable != null)
        {
            grabInteractable.activated.RemoveListener(OnActivated);
            grabInteractable.selectEntered.RemoveListener(OnGrabbed);
        }
    }

    /// <summary>Starts a new randomized round. One live round is used by default.</summary>
    public void ShuffleChambers()
    {
        chamberCount = Mathf.Max(1, chamberCount);
        chambers = new bool[chamberCount];
        int rounds = Mathf.Clamp(liveRoundCount, 0, chamberCount);
        for (int i = 0; i < rounds; i++)
            chambers[i] = true;

        for (int i = chambers.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (chambers[i], chambers[j]) = (chambers[j], chambers[i]);
        }

        chamberIndex = 0;
    }

    private void OnActivated(ActivateEventArgs args)
    {
        Fire(args, null);
    }

    /// <summary>Fires the next chamber. Public so demos and tests can drive the prototype.</summary>
    public void Fire()
    {
        Fire(null, null);
    }

    /// <summary>Fires from the polled controller path and preserves that controller's haptics.</summary>
    public void FireFromInteractor(XRBaseInputInteractor interactor)
    {
        Fire(null, interactor);
    }

    /// <summary>Raised after each shot: (liveRound, targetHit).</summary>
    public event System.Action<bool, bool> ShotResolved;

    /// <summary>Puts the live round in a specific chamber. Used by the demo capture.</summary>
    public void ForceLiveChamber(int liveIndex)
    {
        ShuffleChambers();
        if (chambers == null || chambers.Length == 0)
            return;

        int index = Mathf.Clamp(liveIndex, 0, chambers.Length - 1);
        for (int i = 0; i < chambers.Length; i++)
            chambers[i] = i == index;
        chamberIndex = 0;
    }

    private void Fire(ActivateEventArgs args, XRBaseInputInteractor firingInteractor)
    {
        // PitHand and XRI activation can both report the same trigger press.
        if (Time.unscaledTime < nextFireTime)
            return;
        nextFireTime = Time.unscaledTime + 0.08f;

        if (chambers == null)
            return;

        if (gameComplete)
        {
            UpdateRoundDisplay("ROUND OVER. RELEASE AND PICK UP TO PLAY AGAIN.");
            return;
        }

        if (barrelTip == null)
        {
            Debug.LogError("Shotgun cannot fire because BarrelTip is not assigned.", this);
            return;
        }

        if (chamberIndex >= chambers.Length)
        {
            gameComplete = true;
            UpdateRoundDisplay("ROUND OVER. NO LIVE ROUND. RELEASE AND PICK UP TO PLAY AGAIN.");
            return;
        }

        gameStarted = true;
        bool liveRound = chambers[chamberIndex++];
        bool aimedAtSelf = IsAimedAtPlayer();
        bool hitTarget = Physics.Raycast(barrelTip.position, barrelTip.forward,
            out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Vector3 shotEnd = hitTarget ? hit.point : barrelTip.position + barrelTip.forward * range;
        bool targetWasHit = hitTarget &&
                            hit.collider.GetComponentInParent<TargetHitReceiver>() is TargetHitReceiver;
        string feedback;

        if (liveRound)
        {
            Play(liveShotSound);
            ShowBulletTracer(shotEnd);
            if (muzzleFlash != null)
                muzzleFlash.Play();

            if (targetWasHit && hit.collider.GetComponentInParent<TargetHitReceiver>() is TargetHitReceiver target)
            {
                target.OnShot(hit.point);
                targetHits++;
                feedback = "YOU WIN! LIVE SHOT HIT THE TARGET.";
            }
            else if (aimedAtSelf)
            {
                feedback = "YOU LOSE. LIVE SHOT MISSED THE TARGET.";
            }
            else
            {
                feedback = "YOU LOSE. LIVE SHOT MISSED THE TARGET.";
            }

            gameComplete = true;

            if (aimedAtSelf)
                Debug.Log("Live round aimed toward the player; this prototype causes no damage.", this);

            SendHaptic(args, firingInteractor, 0.8f, 0.16f);
        }
        else
        {
            Play(clickSound);
            SendHaptic(args, firingInteractor, 0.25f, 0.07f);
            feedback = "EMPTY CHAMBER. KEEP AIMING FOR THE LIVE SHOT.";
            if (chamberIndex >= chambers.Length)
            {
                gameComplete = true;
                feedback = "ROUND OVER. NO LIVE ROUND. RELEASE AND PICK UP TO PLAY AGAIN.";
            }
        }

        ShotResolved?.Invoke(liveRound, targetWasHit);
        UpdateRoundDisplay(feedback);
    }

    private void EnsureBulletTracer()
    {
        bulletTracer = GetComponent<LineRenderer>();
        if (bulletTracer == null)
            bulletTracer = gameObject.AddComponent<LineRenderer>();

        bulletTracer.useWorldSpace = true;
        bulletTracer.positionCount = 2;
        bulletTracer.startWidth = 0.022f;
        bulletTracer.endWidth = 0.006f;
        bulletTracer.numCapVertices = 3;
        bulletTracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bulletTracer.receiveShadows = false;
        bulletTracer.enabled = false;

        if (tracerMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader != null)
            {
                tracerMaterial = new Material(shader) { name = "Shotgun Bullet Tracer" };
                if (tracerMaterial.HasProperty("_BaseColor"))
                    tracerMaterial.SetColor("_BaseColor", new Color(1f, 0.48f, 0.08f, 1f));
                if (tracerMaterial.HasProperty("_Color"))
                    tracerMaterial.SetColor("_Color", new Color(1f, 0.48f, 0.08f, 1f));
            }
        }

        if (tracerMaterial != null)
            bulletTracer.sharedMaterial = tracerMaterial;

        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.62f), 0f), new GradientColorKey(new Color(1f, 0.24f, 0.025f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 1f) });
        bulletTracer.colorGradient = gradient;
    }

    /// <summary>Builds a clean, high contrast shotgun at runtime so the held prop is easy to see in VR.</summary>
    private void BuildFreshGunVisual()
    {
        if (!Application.isPlaying || transform.Find("Rebuilt Gun Visual") != null)
            return;

        foreach (var oldRenderer in GetComponentsInChildren<Renderer>(true))
        {
            if (oldRenderer.transform == transform || oldRenderer is LineRenderer)
                continue;
            if (muzzleFlash != null && (oldRenderer.transform == muzzleFlash.transform ||
                                        oldRenderer.transform.IsChildOf(muzzleFlash.transform)))
                continue;
            oldRenderer.enabled = false;
        }

        foreach (var oldCollider in GetComponentsInChildren<Collider>(true))
        {
            if (oldCollider.transform != transform)
                oldCollider.enabled = false;
        }

        rebuiltMetal ??= MakeMaterial("Rebuilt Shotgun Metal", new Color(0.16f, 0.22f, 0.25f), 0.78f);
        rebuiltDarkMetal ??= MakeMaterial("Rebuilt Shotgun Dark Metal", new Color(0.035f, 0.05f, 0.06f), 0.52f);
        rebuiltWood ??= MakeMaterial("Rebuilt Shotgun Wood", new Color(0.30f, 0.13f, 0.055f), 0.12f);
        rebuiltBrass ??= MakeMaterial("Rebuilt Shotgun Brass", new Color(0.78f, 0.43f, 0.11f), 0.7f);
        rebuiltAccent ??= MakeMaterial("Rebuilt Shotgun Cyan", new Color(0.025f, 0.55f, 0.76f), 0.38f);

        var visual = new GameObject("Rebuilt Gun Visual").transform;
        visual.SetParent(transform, false);

        AddGunPart(visual, "Wooden Butt Stock", PrimitiveType.Cube, new Vector3(0f, -0.005f, -0.36f),
            new Vector3(0.115f, 0.15f, 0.48f), Quaternion.identity, rebuiltWood);
        AddGunPart(visual, "Rubber Butt Pad", PrimitiveType.Cube, new Vector3(0f, -0.005f, -0.615f),
            new Vector3(0.12f, 0.17f, 0.045f), Quaternion.identity, rebuiltDarkMetal);
        AddGunPart(visual, "Steel Receiver", PrimitiveType.Cube, new Vector3(0f, 0.005f, -0.005f),
            new Vector3(0.16f, 0.17f, 0.31f), Quaternion.identity, rebuiltMetal);
        AddGunPart(visual, "Receiver Side Plate", PrimitiveType.Cube, new Vector3(0f, 0.025f, 0.015f),
            new Vector3(0.173f, 0.07f, 0.19f), Quaternion.identity, rebuiltDarkMetal);
        AddGunPart(visual, "Pump Fore End", PrimitiveType.Cube, new Vector3(0f, -0.065f, 0.245f),
            new Vector3(0.13f, 0.085f, 0.25f), Quaternion.identity, rebuiltWood);
        AddGunPart(visual, "Main Barrel", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0.39f),
            new Vector3(0.066f, 0.48f, 0.066f), Quaternion.Euler(90f, 0f, 0f), rebuiltDarkMetal);
        AddGunPart(visual, "Magazine Tube", PrimitiveType.Cylinder, new Vector3(0f, -0.035f, 0.39f),
            new Vector3(0.035f, 0.43f, 0.035f), Quaternion.Euler(90f, 0f, 0f), rebuiltMetal);
        AddGunPart(visual, "Barrel Muzzle Ring", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0.815f),
            new Vector3(0.079f, 0.035f, 0.079f), Quaternion.Euler(90f, 0f, 0f), rebuiltBrass);
        AddGunPart(visual, "Pistol Grip", PrimitiveType.Cube, new Vector3(0f, -0.13f, -0.12f),
            new Vector3(0.10f, 0.21f, 0.105f), Quaternion.Euler(-14f, 0f, 0f), rebuiltWood);
        AddGunPart(visual, "Trigger", PrimitiveType.Cube, new Vector3(0f, -0.093f, 0.015f),
            new Vector3(0.018f, 0.055f, 0.018f), Quaternion.identity, rebuiltBrass);
        AddGunPart(visual, "Front Sight", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.76f),
            new Vector3(0.025f, 0.05f, 0.04f), Quaternion.identity, rebuiltAccent);
        AddGunPart(visual, "Rear Sight", PrimitiveType.Cube, new Vector3(0f, 0.105f, 0.105f),
            new Vector3(0.06f, 0.035f, 0.05f), Quaternion.identity, rebuiltBrass);

        if (barrelTip == null)
        {
            barrelTip = new GameObject("BarrelTip").transform;
            barrelTip.SetParent(transform, false);
        }
        barrelTip.localPosition = new Vector3(0f, 0.07f, 0.855f);
        barrelTip.localRotation = Quaternion.identity;

        var attach = transform.Find("Attach");
        if (attach == null)
        {
            attach = new GameObject("Attach").transform;
            attach.SetParent(transform, false);
        }
        attach.localPosition = new Vector3(0f, -0.105f, -0.12f);
        attach.localRotation = Quaternion.identity;
        grabInteractable.attachTransform = attach;

        if (muzzleFlash != null)
        {
            muzzleFlash.transform.localPosition = barrelTip.localPosition;
            muzzleFlash.transform.localRotation = Quaternion.identity;
        }

        var rootCollider = GetComponent<BoxCollider>();
        if (rootCollider == null) rootCollider = gameObject.AddComponent<BoxCollider>();
        rootCollider.center = new Vector3(0f, -0.005f, 0.13f);
        rootCollider.size = new Vector3(0.22f, 0.26f, 1.48f);

        var body = GetComponent<Rigidbody>();
        if (body != null)
        {
            body.mass = 2.4f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    private static Material MakeMaterial(string materialName, Color color, float metallic)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        var material = new Material(shader) { name = materialName, color = color };
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.36f);
        return material;
    }

    private static void AddGunPart(Transform parent, string partName, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localRotation = localRotation;
        var collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    private void ShowBulletTracer(Vector3 endPoint)
    {
        if (bulletTracer == null || barrelTip == null)
            EnsureBulletTracer();
        if (bulletTracer == null)
            return;

        bulletTracer.SetPosition(0, barrelTip.position);
        bulletTracer.SetPosition(1, endPoint);
        bulletTracer.enabled = true;
        if (!Application.isPlaying)
            return;
        if (tracerRoutine != null)
            StopCoroutine(tracerRoutine);
        tracerRoutine = StartCoroutine(HideBulletTracer());
    }

    private IEnumerator HideBulletTracer()
    {
        yield return new WaitForSeconds(0.14f);
        if (bulletTracer != null)
            bulletTracer.enabled = false;
        tracerRoutine = null;
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        NotifyManualGrab();
    }

    /// <summary>Starts or resets a round when PitHand uses its direct attach fallback.</summary>
    public void NotifyManualGrab()
    {
        if (!gameStarted)
        {
            gameStarted = true;
            UpdateRoundDisplay("ROUND STARTED. HIT THE TARGET WHEN THE LIVE ROUND APPEARS.");
            return;
        }

        if (gameComplete)
        {
            roundNumber++;
            targetHits = 0;
            ShuffleChambers();
            gameComplete = false;
            UpdateRoundDisplay("NEW ROUND. HIT THE TARGET WHEN THE LIVE ROUND APPEARS.");
            return;
        }

        UpdateRoundDisplay("ROUND IN PROGRESS. KEEP AIMING FOR THE LIVE SHOT.");
    }

    private void UpdateRoundDisplay(string feedback)
    {
        if (chambers != null && chamberIndex >= chambers.Length && !gameComplete)
            feedback = "ROUND OVER. RELEASE AND PICK UP TO PLAY AGAIN.";

        if (roundDisplay != null)
            roundDisplay.Show(roundNumber, chamberIndex, chamberCount, targetHits, feedback);
    }

    private bool IsAimedAtPlayer()
    {
        if (playerHead == null || barrelTip == null)
            return false;

        Vector3 toHead = playerHead.position - barrelTip.position;
        return toHead.sqrMagnitude <= selfAimDistance * selfAimDistance &&
               Vector3.Angle(barrelTip.forward, toHead) <= selfAimAngle;
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    private static AudioClip GetGeneratedLiveShot()
    {
        if (generatedLiveShot != null)
            return generatedLiveShot;

        const float duration = 0.42f;
        int sampleCount = Mathf.CeilToInt(ProceduralSampleRate * duration);
        var samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)ProceduralSampleRate;
            float noise = Random.Range(-1f, 1f) * Mathf.Exp(-time * 24f);
            float lowBody = Mathf.Sin(2f * Mathf.PI * 68f * time) * Mathf.Exp(-time * 7f);
            float snap = Mathf.Sin(2f * Mathf.PI * 1450f * time) * Mathf.Exp(-time * 65f);
            samples[i] = Mathf.Clamp((noise * 0.48f + lowBody * 0.48f + snap * 0.12f) * 0.85f, -1f, 1f);
        }

        generatedLiveShot = AudioClip.Create("Generated Shot", sampleCount, 1, ProceduralSampleRate, false);
        generatedLiveShot.SetData(samples, 0);
        return generatedLiveShot;
    }

    private static AudioClip GetGeneratedClick()
    {
        if (generatedClick != null)
            return generatedClick;

        const float duration = 0.075f;
        int sampleCount = Mathf.CeilToInt(ProceduralSampleRate * duration);
        var samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)ProceduralSampleRate;
            float envelope = Mathf.Exp(-time * 85f);
            float click = Mathf.Sin(2f * Mathf.PI * 1750f * time) * 0.65f;
            float noise = Random.Range(-1f, 1f) * 0.35f;
            samples[i] = (click + noise) * envelope;
        }

        generatedClick = AudioClip.Create("Generated Empty Click", sampleCount, 1, ProceduralSampleRate, false);
        generatedClick.SetData(samples, 0);
        return generatedClick;
    }

    private static void SendHaptic(ActivateEventArgs args, XRBaseInputInteractor firingInteractor, float amplitude, float duration)
    {
        if (args != null && args.interactorObject is XRBaseInputInteractor actionInteractor)
            actionInteractor.SendHapticImpulse(amplitude, duration);
        else if (firingInteractor != null)
            firingInteractor.SendHapticImpulse(amplitude, duration);
    }
}
