using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Material, Color, Mathf, etc.)

// MEMORY EFFECT CONTROLLER
// Controls the ONE full screen memory effect material (Shader Graphs_Level1ShaderVer1) from a single place.
// Put it on any object in a level (one per level) and drag the material into "Effect Material".
// In the Inspector there is a list of stages, one per memory step:
//   0 = start of the level (nothing collected yet)
//   1, 2, 3 = after the 1st, 2nd, 3rd memory
//   4 = after the last memory (the main memory). Put the NEXT level's primary/secondary colors here.
// Every time a memory is collected the counter goes up by 1 and the material slides smoothly (Lerp) to the
// next stage over "Transition Seconds".
// It listens to the level's LevelMemoryTracker by itself, so nothing has to be wired up by hand.
// NextMemory() is public too, so a UnityEvent can also call it (but then do not leave the tracker listening on,
// or one memory would count twice).
// The material is a file in the project, so when the game stops (OnDisable) it is put back to stage 0.

public class MemoryEffectController : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    // One stage = one set of values for the effect. [System.Serializable] makes it show up in the Inspector.
    [System.Serializable]
    public class Stage
    {
        public string note = "Stage";                      // only a label for you in the Inspector, the code does not use it
        [ColorUsage(true, true)]                           // allows bright (HDR) colors, like the material itself
        public Color primaryColor = new Color(0.24f, 0f, 0.34f, 1f);   // _PrimaryColor
        [ColorUsage(true, true)]
        public Color secondaryColor = new Color(0f, 0.06f, 0.57f, 1f); // _SecondaryColor
        public float vignetteIntensity = 1f;                // _VignetteIntensity
        public float vignetteRadiusPower = 7.86f;           // _VignetteRadiusPower
        public float speed = 1f;                            // _Speed
        public float scale = 21.13f;                        // _Scale
    }

    [Header("Material")]
    [Tooltip("The full screen effect material used by the renderer (Shader Graphs_Level1ShaderVer1).")]
    public Material effectMaterial;

    [Header("Stages (0 = start, 1-3 = memories, 4 = last memory / next level's colors)")]
    public Stage[] stages = new Stage[5]; // 5 stages by default, the Inspector can add or remove more

    [Header("Transition")]
    [Tooltip("How many seconds the slide from one stage to the next takes.")]
    [Min(0f)]                              // the Inspector never lets this go below 0
    public float transitionSeconds = 0.8f;

    [Header("Counting")]
    [Tooltip("ON = goes to the next stage by itself whenever the level's LevelMemoryTracker counts a memory.")]
    public bool listenToMemoryTracker = true;

    // The names of the material's properties, turned into numbers once in Awake (faster than using the text every frame).
    private int primaryColorId;
    private int secondaryColorId;
    private int vignetteIntensityId;
    private int vignetteRadiusPowerId;
    private int speedId;
    private int scaleId;

    private int memoryCount;         // how many memories were collected (= which stage we are going to)
    private bool transitioning;      // true while the slide to the next stage runs
    private float elapsedSeconds;    // how long the current slide has run
    private Stage fromValues = new Stage(); // the values the material had when the slide started
    private LevelMemoryTracker tracker;     // the level's memory counter we listen to

    // Awake runs once, when the object is created: look up the property numbers.
    private void Awake()
    {
        primaryColorId = Shader.PropertyToID("_PrimaryColor");
        secondaryColorId = Shader.PropertyToID("_SecondaryColor");
        vignetteIntensityId = Shader.PropertyToID("_VignetteIntensity");
        vignetteRadiusPowerId = Shader.PropertyToID("_VignetteRadiusPower");
        speedId = Shader.PropertyToID("_Speed");
        scaleId = Shader.PropertyToID("_Scale");
    }

    // Start runs once, after every object's Awake: show stage 0 and start listening to the tracker.
    private void Start()
    {
        if (effectMaterial == null) Debug.LogError(name + ": MemoryEffectController has no Effect Material.", this);
        if (stages == null || stages.Length == 0) Debug.LogError(name + ": MemoryEffectController has no stages.", this);

        memoryCount = 0;
        ApplyStage(GetStage(0)); // every level starts from its own stage 0

        if (!listenToMemoryTracker) return;
        tracker = LevelMemoryTracker.Current; // the tracker of this level
        if (tracker == null)
        {
            Debug.LogWarning(name + ": there is no LevelMemoryTracker in the scene, so the effect will not change by itself.", this);
            return;
        }
        tracker.SmallCountChanged += HandleSmallCollected; // "when a small memory is counted, call HandleSmallCollected"
        tracker.MainCollected += HandleMainCollected;      // "when the main memory is collected, call HandleMainCollected"
    }

    // OnDisable runs when this object is switched off, destroyed, or when Play mode stops.
    private void OnDisable()
    {
        // Stop listening, so the tracker does not call a script that is gone.
        if (tracker != null)
        {
            tracker.SmallCountChanged -= HandleSmallCollected;
            tracker.MainCollected -= HandleMainCollected;
            tracker = null;
        }

        transitioning = false;
        ApplyStage(GetStage(0)); // put the material file back to stage 0, so it is not left changed
    }

    // The tracker calls this when a small memory is counted. (collected, required) are not needed here.
    private void HandleSmallCollected(int collected, int required)
    {
        NextMemory();
    }

    // The tracker calls this when the main memory is collected.
    private void HandleMainCollected()
    {
        NextMemory();
    }

    // THE function: one more memory collected. Adds 1 to the counter and slides to that stage.
    // Public with no parameters, so a UnityEvent can call it too.
    public void NextMemory()
    {
        if (effectMaterial == null || stages == null || stages.Length == 0) return; // nothing to change

        if (memoryCount >= stages.Length - 1) return; // already at the last stage: nothing further to go to
        memoryCount++;

        ReadMaterial(fromValues); // start the slide from what the material shows RIGHT NOW (even mid-slide)
        elapsedSeconds = 0f;
        transitioning = true;
    }

    // Update runs every frame, but only does something while a slide runs.
    private void Update()
    {
        if (!transitioning) return;

        elapsedSeconds += Time.deltaTime;

        float t = 1f; // 0 = old stage, 1 = new stage
        if (transitionSeconds > 0f) t = Mathf.Clamp01(elapsedSeconds / transitionSeconds);
        float eased = Mathf.SmoothStep(0f, 1f, t); // starts and ends gently

        Stage to = GetStage(memoryCount);
        effectMaterial.SetColor(primaryColorId, Color.Lerp(fromValues.primaryColor, to.primaryColor, eased));
        effectMaterial.SetColor(secondaryColorId, Color.Lerp(fromValues.secondaryColor, to.secondaryColor, eased));
        effectMaterial.SetFloat(vignetteIntensityId, Mathf.Lerp(fromValues.vignetteIntensity, to.vignetteIntensity, eased));
        effectMaterial.SetFloat(vignetteRadiusPowerId, Mathf.Lerp(fromValues.vignetteRadiusPower, to.vignetteRadiusPower, eased));
        effectMaterial.SetFloat(speedId, Mathf.Lerp(fromValues.speed, to.speed, eased));
        effectMaterial.SetFloat(scaleId, Mathf.Lerp(fromValues.scale, to.scale, eased));

        if (t >= 1f) transitioning = false; // the slide is finished
    }

    // Returns the stage with this number (or null if the list is empty). Too big a number gives the last stage.
    private Stage GetStage(int index)
    {
        if (stages == null || stages.Length == 0) return null;
        if (index > stages.Length - 1) index = stages.Length - 1;
        if (index < 0) index = 0;
        return stages[index];
    }

    // Writes all of a stage's values into the material at once (no slide).
    private void ApplyStage(Stage stage)
    {
        if (effectMaterial == null || stage == null) return;

        effectMaterial.SetColor(primaryColorId, stage.primaryColor);
        effectMaterial.SetColor(secondaryColorId, stage.secondaryColor);
        effectMaterial.SetFloat(vignetteIntensityId, stage.vignetteIntensity);
        effectMaterial.SetFloat(vignetteRadiusPowerId, stage.vignetteRadiusPower);
        effectMaterial.SetFloat(speedId, stage.speed);
        effectMaterial.SetFloat(scaleId, stage.scale);
    }

    // Copies the material's current values into 'into' (used as the starting point of a slide).
    private void ReadMaterial(Stage into)
    {
        into.primaryColor = effectMaterial.GetColor(primaryColorId);
        into.secondaryColor = effectMaterial.GetColor(secondaryColorId);
        into.vignetteIntensity = effectMaterial.GetFloat(vignetteIntensityId);
        into.vignetteRadiusPower = effectMaterial.GetFloat(vignetteRadiusPowerId);
        into.speed = effectMaterial.GetFloat(speedId);
        into.scale = effectMaterial.GetFloat(scaleId);
    }

    // Reset() runs in the editor when the script is first added (or Reset is chosen): fill in 5 named stages.
    private void Reset()
    {
        stages = new Stage[5];
        for (int i = 0; i < stages.Length; i++) stages[i] = new Stage();
        stages[0].note = "0: Start";
        stages[1].note = "1: Memory 1";
        stages[2].note = "2: Memory 2";
        stages[3].note = "3: Memory 3";
        stages[4].note = "4: Last memory (next level's colors)";
    }
}
