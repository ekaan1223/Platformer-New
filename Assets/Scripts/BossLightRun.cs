using System.Collections;          // gives us IEnumerator, for coroutines (code that runs over several frames)
using System.Collections.Generic;  // gives us List
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, Light, Transform, etc.)
using UnityEngine.Events;          // gives us UnityEvent (the event lists you can fill in the Inspector)

// BOSS LIGHT RUN
// A dark platform run for one round of the boss fight (Round 3). BossRoundFight starts and stops it.
// Drag this component into the round's "Light Run" box. Empty box = a normal round.
//
// The run is a list of SECTIONS, played in order. One section:
//   1. RISE   : its platforms come up quickly. One big spotlight covers all of them.
//   2. NARROW : when the player steps on a platform, the light waits a moment, then slowly narrows toward the
//               section's end. A platform that is no longer in the light shakes and falls.
//   3. FORK   : two ways. The bright guide light shows the correct next platform. Wrong ones fall the moment they are stepped on.
//   4. ARENA  : (optional) a grid of tiles at the end. The path falls and enemies come out of the ground.
//               The light narrows here too, and dark tiles fall. The tiles inside the last small circle never fall.
//               The next section rises only when all the enemies are dead.
//
// CLIMB : a section with "Climb" on is different. Only a few platforms ahead of the player are up. The darkness comes
//         after the player and drops the platforms one by one, from the bottom. The red light moves along.
// THE END: with "Reveal Boss At End" the darkness lifts when the player reaches the last arena, the boss spots go on
//         one by one, the boss roars, and only then it can be hit.
//
// Falling: before an arena the player restarts the stretch. After reaching an arena they come back on its last tiles.
//
// HOW TO ADD A SECTION (all by hand):
//   1. Add platforms (PF_Boss_Platform_01a) under Round03Path and move them where you want.
//   2. Add two empty objects: where the light starts and where it ends.
//   3. Add an element to "Sections" and drag everything into its boxes.
//      An arena also needs its tiles (select them all and drop them on the words "Arena Tiles"), an Arena Light End,
//      enemy prefabs and empty objects for the spawn points (on top of the tiles).
// Select this object to see the light in the Scene view: yellow = wide at the start, red = narrow at the end,
// blue = the last circle of an arena fight.

public class BossLightRun : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    // Everything about ONE section. [System.Serializable] lets Unity show it as a foldout in the Inspector.
    [System.Serializable]
    public class LightSection
    {
        [Tooltip("Just a name to find the section in the list.")]
        public string label = "Section";

        [Header("Platforms")]
        [Tooltip("The correct way, in order (WITHOUT the arena).")]
        public RisingPlatform[] pathPlatforms;
        [Tooltip("The wrong way at the forks. They shake and fall when the player steps on them.")]
        public RisingPlatform[] wrongPlatforms;
        [Tooltip("The correct platforms the bright guide light points at (the ones at a fork). " +
                 "They must also be in Path Platforms. Empty = no guide light.")]
        public RisingPlatform[] guidedPlatforms;

        [Header("Light")]
        [Tooltip("Where the lit area begins (an empty object, at about the height of the first platforms).")]
        public Transform lightStart;
        [Tooltip("Where the light ends up (the arena's middle, or the boss).")]
        public Transform lightEnd;
        [Tooltip("How far the wide light reaches past Light Start (meters).")]
        [Min(0f)] public float startMargin = 2f;
        [Tooltip("The radius of the light when it is fully narrowed (meters).")]
        [Min(0.5f)] public float endRadius = 4.8f;
        [Tooltip("Seconds the light stays wide after the player steps on the first platform.")]
        [Min(0f)] public float holdSeconds = 1.5f;
        [Tooltip("Seconds the light needs to narrow. Smaller = harder.")]
        [Min(0.1f)] public float shrinkSeconds = 12f;

        [Header("Rising")]
        [Tooltip("Seconds between one platform rising and the next one.")]
        [Min(0f)] public float secondsBetweenPlatforms = 0.15f;
        [Tooltip("Seconds a platform waits before it rises.")]
        [Min(0f)] public float warningSeconds = 0.2f;
        [Tooltip("Seconds a platform needs to come up.")]
        [Min(0.05f)] public float riseSeconds = 0.5f;

        [Header("Climb (optional)")]
        [Tooltip("ON = a climb: the platforms rise just ahead of the player and the darkness drops them from behind. " +
                 "Hold Seconds = how long the darkness waits. Start Margin = how far the light reaches past the platforms. " +
                 "Wrong platforms rise and fall together with the path platforms at their height.")]
        public bool climb = false;
        [Tooltip("How many platforms ahead of the player are up.")]
        [Min(1)] public int climbAhead = 3;
        [Tooltip("Seconds between one platform falling into the dark and the next one. Smaller = harder.")]
        [Min(0.1f)] public float chaseSeconds = 1.6f;
        [Tooltip("The darkness is never more than this many platforms behind the player.")]
        [Min(1)] public int chaseMaxBehind = 3;

        [Header("Checkpoint (optional, only without an arena)")]
        [Tooltip("ON = after this section the player comes back on its last platform when they fall.")]
        public bool checkpointAtEnd = false;

        [Header("Arena at the end (optional)")]
        [Tooltip("The tiles of the fight. Empty = no fight: the next section comes when the player reaches the last path platform. " +
                 "To fill it, select all the tiles and drop them on the words 'Arena Tiles'.")]
        public RisingPlatform[] arenaTiles;
        [Tooltip("Seconds until all the tiles have started to rise.")]
        [Min(0f)] public float arenaRaiseSeconds = 1f;
        [Tooltip("Where the light ends up during the fight (on top of the tiles). The tiles around it never fall, " +
                 "and the player comes back here after a fall. Empty = the light does not narrow during the fight.")]
        public Transform arenaLightEnd;
        [Tooltip("The radius of the light at the end of the fight (meters). Tiles inside it never fall.")]
        [Min(1.5f)] public float arenaEndRadius = 3.5f;
        [Tooltip("Seconds the light covers the whole arena before it starts to narrow.")]
        [Min(0f)] public float arenaHoldSeconds = 4f;
        [Tooltip("Seconds the light needs to narrow during the fight. Smaller = harder.")]
        [Min(0.1f)] public float arenaShrinkSeconds = 40f;
        [Tooltip("Enemy prefabs (EnemyAI + Damageable). One is picked at random for each spawn point.")]
        public GameObject[] enemyPrefabs;
        [Tooltip("Where the enemies come out, on top of the tiles. One enemy for each point. " +
                 "In the last section with Reveal Boss At End on, they come out when the boss roars.")]
        public Transform[] enemySpawnPoints;
    }

    // A scene light that goes dark during the run.
    [System.Serializable]
    public class DimmedLight
    {
        [Tooltip("The light that gets darker.")]
        public Light light;
        [Tooltip("How bright it is during the run (0 = off, 1 = unchanged).")]
        [Range(0f, 1f)] public float brightness = 0f;
    }

    // One platform and the spot where it was placed by hand (it moves away from there when it rises and falls).
    private class PlatformSpot
    {
        public RisingPlatform platform;
        public Vector3 position;
        public Quaternion rotation;
    }

    // The platforms of one section with their spots, worked out once in Setup.
    private class SectionSpots
    {
        public List<PlatformSpot> path = new List<PlatformSpot>();
        public List<PlatformSpot> wrong = new List<PlatformSpot>();
        public List<PlatformSpot> arena = new List<PlatformSpot>(); // the arena tiles (empty = no arena)
    }

    [Header("Sections (played in order)")]
    [SerializeField] private LightSection[] sections;

    [Header("Run lights (spotlights that point straight down; colour and brightness are set on the lights)")]
    [Tooltip("The big light that narrows.")]
    [SerializeField] private Light sectionLight;
    [Tooltip("The small bright light that shows the correct way at a fork.")]
    [SerializeField] private Light guideLight;
    [Tooltip("How high the lights hang above the platforms (meters). Keep them under the trapeze, or it blocks the light.")]
    [SerializeField, Min(1f)] private float lightHeight = 14f;
    [Tooltip("The sharp part of the light circle (1 = hard edge, smaller = softer edge).")]
    [SerializeField, Range(0f, 1f)] private float sharpPart = 0.9f;
    [Tooltip("Seconds the big light takes to move to the next section or to the arena.")]
    [SerializeField, Min(0f)] private float lightMoveSeconds = 1.5f;
    [Tooltip("The radius of the guide light on a platform (meters).")]
    [SerializeField, Min(0.1f)] private float guideRadius = 1.6f;
    [Tooltip("How fast the guide light glides to the next platform (meters per second).")]
    [SerializeField, Min(0.1f)] private float guideSpeed = 12f;

    [Header("Darkness during the run")]
    [Tooltip("The scene's other lights. They get darker during the run and go back to normal afterwards.")]
    [SerializeField] private DimmedLight[] dimmedLights;
    [Tooltip("How bright the ambient light is during the run (1 = unchanged).")]
    [SerializeField, Range(0f, 1f)] private float ambientBrightness = 0.02f;
    [Tooltip("How strong the reflections of the sky are during the run (1 = unchanged).")]
    [SerializeField, Range(0f, 1f)] private float reflectionBrightness = 0f;
    [Tooltip("Seconds the scene takes to get dark (and bright again).")]
    [SerializeField, Min(0f)] private float darkenSeconds = 1.5f;

    [Header("Falling platforms")]
    [Tooltip("How long a platform shakes after it lost the light (seconds).")]
    [SerializeField, Min(0f)] private float darkShakeSeconds = 0.8f;
    [Tooltip("How long a wrong platform shakes when the player steps on it (seconds). 0 = it falls at once and nobody can stand on it.")]
    [SerializeField, Min(0f)] private float wrongShakeSeconds = 0f;
    [Tooltip("How long the fall of a wrong platform takes (seconds).")]
    [SerializeField, Min(0.05f)] private float wrongDropSeconds = 0.5f;
    [Tooltip("How far a platform shakes to the sides (meters).")]
    [SerializeField, Min(0f)] private float shakeMeters = 0.05f;
    [Tooltip("How deep a platform falls before it disappears (meters).")]
    [SerializeField, Min(0.1f)] private float dropDepth = 8f;
    [Tooltip("How long the fall takes (seconds).")]
    [SerializeField, Min(0.05f)] private float dropSeconds = 0.9f;
    [Tooltip("How far under its spot a platform starts before it rises (meters).")]
    [SerializeField, Min(0.1f)] private float platformRiseDepth = 3f;

    [Header("Enemies on the arenas")]
    [Tooltip("The size of the enemies. 1 = the same as in the other rounds. 0 = the prefab's own size.")]
    [SerializeField, Min(0f)] private float enemyScale = 1f;
    [Tooltip("Seconds between one enemy and the next.")]
    [SerializeField, Min(0f)] private float secondsBetweenEnemies = 0.3f;
    [Tooltip("How far under the arena an enemy starts (meters).")]
    [SerializeField, Min(0f)] private float enemyRiseDepth = 2f;
    [Tooltip("How long an enemy needs to climb out (seconds).")]
    [SerializeField, Min(0.05f)] private float enemyRiseSeconds = 1f;
    [Tooltip("An enemy this far under the arena has fallen off: it is removed and counts as dead (meters). Must be more than Enemy Rise Depth.")]
    [SerializeField, Min(0.5f)] private float enemyFallDepth = 3f;
    [Tooltip("Seconds between the last enemy's death and the next section rising.")]
    [SerializeField, Min(0f)] private float pauseAfterFightSeconds = 0.8f;

    [Header("The end: the boss in the light (optional)")]
    [Tooltip("ON = the boss can only be hit after the player reached the last arena and the boss was revealed there.")]
    [SerializeField] private bool revealBossAtEnd = false;
    [Tooltip("The spotlights on the boss. They stay off until the reveal and then go on one by one.")]
    [SerializeField] private Light[] bossSpots;
    [Tooltip("Seconds between one boss spot and the next.")]
    [SerializeField, Min(0f)] private float secondsBetweenSpots = 0.5f;
    [Tooltip("The boss's Animator. Empty = no roar.")]
    [SerializeField] private Animator bossAnimator;
    [Tooltip("The Animator trigger of the roar. Empty = no roar.")]
    [SerializeField] private string roarTrigger = "Roar";
    [Tooltip("Seconds the roar takes. The boss can be hit after it.")]
    [SerializeField, Min(0f)] private float revealRoarSeconds = 2.6f;

    [Header("Events (hook sounds / effects here)")]
    [Tooltip("Fires when the player steps on a wrong platform.")]
    [SerializeField] private UnityEvent onWrongPlatform;
    [Tooltip("Fires every time a boss spot goes on.")]
    [SerializeField] private UnityEvent onBossSpotOn;
    [Tooltip("Fires when the boss roars at the reveal.")]
    [SerializeField] private UnityEvent onRevealRoar;

    private const float FeetTolerance = 0.3f; // the feet may be this far above / below a platform's top and still count as standing on it

    private SectionSpots[] sectionSpots; // the platforms and their spots, one element per section (filled in Setup)
    private bool usable;                 // true if Setup found everything the run needs
    private bool running;                // true while the run is being played
    private bool fighting;               // true while the player fights on an arena
    private bool revealing;              // true from the moment the last arena was reached: nothing falls or restarts any more
    private bool revealed;               // true once the reveal is over: now the boss can be hit
    private int restartSection;          // the section to start again from after a fall
    private List<PlatformSpot> leftBehind = new List<PlatformSpot>(); // what the player still stands on from the section before: it falls when they have moved on
    private List<PlatformSpot> safeTiles = new List<PlatformSpot>();  // the arena tiles that survived the last fight: they come back after a fall

    private PlayerController player;         // the scene's player (given by BossRoundFight)
    private CharacterController playerBody;  // the player's body, to find the feet

    private bool hasRespawnPoint;        // true once an arena was reached
    private Vector3 respawnPosition;     // the safe spot on that arena

    private Vector3 lightCentre;         // the middle of the light circle (at platform height)
    private float lightRadius;           // the radius of the circle at that height
    private Coroutine lightMove;         // the running "move the light" coroutine (null = none)

    private float darkness;              // 0 = normal scene, 1 = dark
    private float[] normalIntensities;   // the brightness of the dimmed lights before the run
    private Color normalSky;             // the ambient colours before the run
    private Color normalEquator;
    private Color normalGround;
    private float normalReflection;      // the strength of the reflections before the run
    private Color normalFog;             // the colour of the fog before the run

    private List<GameObject> enemies = new List<GameObject>();         // the enemies on the arena
    private List<Damageable> enemyHealth = new List<Damageable>();     // their health (same order)
    private Transform waitingRoom;       // a switched-off object: enemies are made inside it, so they can be resized before their scripts start

    // True once the player reached an arena: a fall brings them back there.
    public bool HasRespawnPoint
    {
        get { return running && hasRespawnPoint; }
    }

    // False while the run still hides the boss in the dark. BossRoundFight asks before it counts a hit.
    public bool BossCanBeHit
    {
        get { return !running || !revealBossAtEnd || revealed; }
    }

    // True once the player reached the last arena, where the boss is. BossRoundFight remembers it for a retry after dying.
    public bool AtTheTop
    {
        get { return running && revealing; }
    }

    // Where the player comes back after a fall (only if HasRespawnPoint).
    public Vector3 RespawnPosition
    {
        get { return respawnPosition; }
    }

    // ---- Called by BossRoundFight ---------------------------------------------

    // Called once when the fight starts, BEFORE the platforms are hidden: remembers every spot and the normal lights.
    // Every platform of the run is added to 'allPlatforms', so BossRoundFight hides and sinks them like its own.
    public void Setup(List<RisingPlatform> allPlatforms)
    {
        usable = true;
        int count = 0;
        if (sections != null) count = sections.Length;
        if (count == 0) Problem("add at least one Section.");
        if (sectionLight == null) Problem("Section Light is empty.");
        if (guideLight == null) Debug.LogWarning(name + ": Guide Light is empty, so the forks show no correct way.", this);
        if (bossAnimator == null) Debug.LogWarning(name + ": Boss Animator is empty, so the boss does not roar at the reveal.", this);
        if (revealBossAtEnd && (bossSpots == null || bossSpots.Length == 0)) Debug.LogWarning(name + ": Boss Spots is empty, so no light goes on at the reveal.", this);

        sectionSpots = new SectionSpots[count];
        for (int i = 0; i < count; i++)
        {
            LightSection section = sections[i];
            SectionSpots spots = new SectionSpots();
            AddSpots(section.pathPlatforms, spots.path, section.label, allPlatforms);
            AddSpots(section.wrongPlatforms, spots.wrong, section.label, allPlatforms);
            AddSpots(section.arenaTiles, spots.arena, section.label, allPlatforms);
            sectionSpots[i] = spots;

            if (spots.path.Count == 0) Problem(section.label + " has no Path Platforms.");
            if (section.lightStart == null || section.lightEnd == null) Problem(section.label + " needs a Light Start and a Light End.");
            CheckArena(section, spots.arena);
            if (spots.arena.Count > 0 && !section.climb && (section.enemyPrefabs == null || section.enemyPrefabs.Length == 0 ||
                section.enemySpawnPoints == null || section.enemySpawnPoints.Length == 0))
            {
                Debug.LogWarning(name + ": the arena of " + section.label + " has no enemies or spawn points, so there is no fight.", this);
            }
        }

        // Remember how bright everything is, so it can be put back.
        int lightCount = 0;
        if (dimmedLights != null) lightCount = dimmedLights.Length;
        normalIntensities = new float[lightCount];
        for (int i = 0; i < lightCount; i++)
        {
            if (dimmedLights[i].light != null) normalIntensities[i] = dimmedLights[i].light.intensity;
            else Debug.LogWarning(name + ": Dimmed Lights has an empty element.", this);
        }
        normalSky = RenderSettings.ambientSkyColor;
        normalEquator = RenderSettings.ambientEquatorColor;
        normalGround = RenderSettings.ambientGroundColor;
        normalReflection = RenderSettings.reflectionIntensity;
        normalFog = RenderSettings.fogColor;

        SwitchRunLightsOff();
        SwitchBossSpotsOff();
    }

    // Starts the run from the first section.
    // atTop = the player died in the last fight: skip the way up and start on the last arena.
    public void Begin(PlayerController scenePlayer, CharacterController scenePlayerBody, bool atTop)
    {
        if (!usable || scenePlayer == null || scenePlayerBody == null)
        {
            Debug.LogError(name + ": the light run can't start (see the messages above).", this);
            return;
        }

        StopAllCoroutines(); // e.g. the lights still going back to normal
        lightMove = null;
        player = scenePlayer;
        playerBody = scenePlayerBody;
        running = true;
        fighting = false;
        revealing = false;
        revealed = false;
        hasRespawnPoint = false;
        restartSection = 0;
        SwitchBossSpotsOff();
        leftBehind.Clear();
        safeTiles.Clear();

        if (atTop && revealBossAtEnd && sectionSpots[sections.Length - 1].arena.Count > 0)
        {
            StartAtTop();
            return;
        }

        StartCoroutine(FadeDarkness(1f));
        StartCoroutine(PlaySections(0, true));
    }

    // Puts the last arena in place at once and plays the reveal of the boss again.
    // BossRoundFight moves the player to the respawn position right after this.
    private void StartAtTop()
    {
        int last = sections.Length - 1;
        List<PlatformSpot> tiles = sectionSpots[last].arena;
        for (int i = 0; i < tiles.Count; i++) tiles[i].platform.PlaceNow(tiles[i].position, tiles[i].rotation);
        Physics.SyncTransforms(); // the floor is solid right now, not only at the next physics step

        hasRespawnPoint = true;
        respawnPosition = GetArenaLightEnd(sections[last]).position + Vector3.up * 0.05f;
        restartSection = sections.Length;
        SetDarkness(1f);
        StartCoroutine(RevealBoss());
    }

    // Stops the run: no more light, no enemies, and the scene gets bright again.
    // The platforms are hidden or sunk by BossRoundFight (they are in its list).
    public void StopRun()
    {
        if (!running) return;

        running = false;
        fighting = false;
        hasRespawnPoint = false;
        leftBehind.Clear();
        safeTiles.Clear();
        StopAllCoroutines();
        lightMove = null;
        RemoveEnemies();
        SwitchRunLightsOff();

        if (isActiveAndEnabled) StartCoroutine(FadeDarkness(0f));
        else SetDarkness(0f); // a switched-off object can't run coroutines
    }

    // Called after a fall, while the screen is dark. Before an arena the stretch starts again, with the light wide.
    // During an arena fight nothing changes: the enemies stay.
    public void RestartAfterFall()
    {
        if (!running || fighting || revealing) return; // at the top nothing falls any more, so nothing has to start again

        StopAllCoroutines();
        lightMove = null;
        SetDarkness(1f); // the fade was stopped too, so finish it
        if (guideLight != null) guideLight.enabled = false;

        for (int i = restartSection; i < sectionSpots.Length; i++) HideSection(sectionSpots[i]);

        // The safe tiles of the last arena are the floor the player comes back on. Put back the ones that fell.
        leftBehind.Clear();
        for (int i = 0; i < safeTiles.Count; i++)
        {
            if (!safeTiles[i].platform.IsUp) safeTiles[i].platform.PlaceNow(safeTiles[i].position, safeTiles[i].rotation);
            leftBehind.Add(safeTiles[i]);
        }
        Physics.SyncTransforms(); // the floor is solid right now, not only at the next physics step
        StartCoroutine(PlaySections(restartSection, true));
    }

    // ---- The run ----------------------------------------------------------------

    // Plays the sections one after another, beginning with number 'first'.
    // jumpLight = the light is wide right away (otherwise it glides there from the last section).
    private IEnumerator PlaySections(int first, bool jumpLight)
    {
        for (int i = first; i < sections.Length; i++)
        {
            LightSection section = sections[i];
            SectionSpots spots = sectionSpots[i];
            bool isLast = i == sections.Length - 1;

            // The wide light, over the whole section.
            float moveSeconds = lightMoveSeconds;
            if (jumpLight) moveSeconds = 0f;
            jumpLight = false; // only for the first one
            if (section.climb)
            {
                yield return StartCoroutine(PlayClimb(section, spots, moveSeconds)); // until the player is at the top
            }
            else
            {
                StartLightMove(GetLightCentre(section, 0f), GetLightRadius(section, 0f), moveSeconds);
                yield return StartCoroutine(RaiseSection(section, spots));
                yield return StartCoroutine(PlayStretch(section, spots, isLast)); // until the player is at the end
            }

            if (spots.arena.Count == 0) // no fight: go on with the next section
            {
                PlatformSpot last = spots.path[spots.path.Count - 1];
                DropPlatforms(spots, last);
                leftBehind.Clear();
                leftBehind.Add(last); // the player stands on it: it falls when they reach the next section
                if (section.checkpointAtEnd) // from here a fall never repeats this section
                {
                    hasRespawnPoint = true;
                    respawnPosition = last.position + Vector3.up * 0.05f;
                    restartSection = i + 1;
                    safeTiles.Clear();
                    safeTiles.Add(last); // it is put back after a fall
                }
                continue;
            }

            // The arena is the new place to come back to. From here a fall never repeats this section.
            hasRespawnPoint = true;
            respawnPosition = GetArenaLightEnd(section).position + Vector3.up * 0.05f;
            restartSection = i + 1;
            fighting = true;
            if (guideLight != null) guideLight.enabled = false;
            DropPlatforms(spots, null);
            StartLightMove(section.lightEnd.position, section.endRadius, lightMoveSeconds);
            if (isLast && revealBossAtEnd) yield return new WaitForSeconds(pauseAfterFightSeconds); // these enemies wait for the boss's roar (see RevealBoss)
            else yield return StartCoroutine(FightOnArena(section, spots.arena));

            // The tiles that are left are the floor for the next section.
            safeTiles.Clear();
            leftBehind.Clear();
            for (int t = 0; t < spots.arena.Count; t++)
            {
                if (!spots.arena[t].platform.IsUp) continue; // it fell, or it is shaking
                safeTiles.Add(spots.arena[t]);
                leftBehind.Add(spots.arena[t]);
            }
            fighting = false;
        }

        if (revealBossAtEnd) yield return StartCoroutine(RevealBoss());
    }

    // The end of the run: the boss spots go on one by one, the darkness lifts and the boss roars.
    // If the last section has enemies, they come out with the roar. When all of them are dead, the spots go on
    // one by one again and the boss roars a second time. Then the boss can be hit.
    private IEnumerator RevealBoss()
    {
        revealing = true;
        if (lightMove != null) StopCoroutine(lightMove); // the red light has nothing to do any more
        lightMove = null;
        SwitchRunLightsOff();

        yield return StartCoroutine(SwitchBossSpotsOn());
        StartCoroutine(FadeDarkness(0f));
        Roar();

        int last = sections.Length - 1;
        LightSection section = sections[last];
        if (section.enemySpawnPoints != null && section.enemySpawnPoints.Length > 0 && sectionSpots[last].arena.Count > 0)
        {
            yield return StartCoroutine(FightOnArena(section, sectionSpots[last].arena)); // the last fight, until all are dead
            SwitchBossSpotsOff();
            yield return StartCoroutine(SwitchBossSpotsOn()); // the sign that the boss is open now
            Roar();
        }

        if (revealRoarSeconds > 0f) yield return new WaitForSeconds(revealRoarSeconds);
        revealed = true;
    }

    // The boss roars (animation and event).
    private void Roar()
    {
        if (bossAnimator != null && !string.IsNullOrEmpty(roarTrigger)) bossAnimator.SetTrigger(roarTrigger);
        if (onRevealRoar != null) onRevealRoar.Invoke();
    }

    // Switches the boss spots on, one after another.
    private IEnumerator SwitchBossSpotsOn()
    {
        int count = 0;
        if (bossSpots != null) count = bossSpots.Length;
        for (int i = 0; i < count; i++)
        {
            if (bossSpots[i] == null) continue;
            bossSpots[i].enabled = true;
            if (onBossSpotOn != null) onBossSpotOn.Invoke();
            if (secondsBetweenSpots > 0f) yield return new WaitForSeconds(secondsBetweenSpots);
        }
    }

    // Raises the arena tiles in the order of the list, all within "Arena Raise Seconds".
    private IEnumerator RaiseArena(LightSection section, List<PlatformSpot> tiles)
    {
        int raised = 0;
        float elapsed = 0f;
        while (raised < tiles.Count)
        {
            elapsed += Time.deltaTime;
            int wanted = tiles.Count; // how many should be on their way by now
            if (section.arenaRaiseSeconds > 0f) wanted = Mathf.Min(tiles.Count, Mathf.CeilToInt(tiles.Count * elapsed / section.arenaRaiseSeconds));
            while (raised < wanted)
            {
                RaisePlatform(section, tiles[raised]);
                raised++;
            }
            yield return null; // wait one frame
        }
    }

    // Raises all the platforms of a section, one shortly after another, and waits until the last one is up.
    // The arena tiles come up at the same time.
    private IEnumerator RaiseSection(LightSection section, SectionSpots spots)
    {
        Coroutine arenaRise = StartCoroutine(RaiseArena(section, spots.arena));

        for (int i = 0; i < spots.path.Count; i++)
        {
            RaisePlatform(section, spots.path[i]);
            if (section.secondsBetweenPlatforms > 0f) yield return new WaitForSeconds(section.secondsBetweenPlatforms);
        }
        for (int i = 0; i < spots.wrong.Count; i++)
        {
            RaisePlatform(section, spots.wrong[i]);
            if (section.secondsBetweenPlatforms > 0f) yield return new WaitForSeconds(section.secondsBetweenPlatforms);
        }
        yield return arenaRise; // wait until every tile is on its way

        yield return new WaitForSeconds(section.warningSeconds + section.riseSeconds);
    }

    // Raises one platform to its spot. Lifetime 0 = it stays up until this script drops it.
    private void RaisePlatform(LightSection section, PlatformSpot spot)
    {
        spot.platform.Rise(spot.position, spot.rotation, platformRiseDepth, section.warningSeconds, section.riseSeconds, 0f);
    }

    // The platforming part: narrows the light, drops the dark and the wrong platforms and moves the guide light.
    // Ends when the player reaches the arena (or the last platform, if there is no arena).
    // The last section of the run without an arena never ends here: it goes on until the boss is hit.
    private IEnumerator PlayStretch(LightSection section, SectionSpots spots, bool isLast)
    {
        bool started = false;                  // true once the player stood on a platform of this section
        float holdLeft = section.holdSeconds;  // the light still stays wide for this long
        float narrowTime = 0f;                 // seconds the light has been narrowing
        int reached = -1;                      // the farthest path platform the player stood on (-1 = none)

        while (true)
        {
            // Where is the player?
            for (int i = 0; i < spots.path.Count; i++)
            {
                if (i > reached && IsPlayerOn(spots.path[i].platform)) reached = i;
            }
            bool onWrong = DropWrongPlatformUnderPlayer(spots);
            if (reached >= 0 || onWrong) started = true;
            if (started) DropLeftBehind(); // the player has moved on from the section before

            // Are we there?
            if (spots.arena.Count > 0)
            {
                for (int i = 0; i < spots.arena.Count; i++)
                {
                    if (IsPlayerOn(spots.arena[i].platform)) yield break;
                }
            }
            else if (!isLast && IsPlayerOn(spots.path[spots.path.Count - 1].platform)) yield break;

            // The light: first wide, then narrower and narrower.
            if (started && lightMove == null)
            {
                if (holdLeft > 0f) holdLeft -= Time.deltaTime;
                else
                {
                    narrowTime += Time.deltaTime;
                    float part = Mathf.Clamp01(narrowTime / section.shrinkSeconds); // 0 = wide, 1 = fully narrowed
                    SetLight(GetLightCentre(section, part), GetLightRadius(section, part));
                    DropDarkPlatforms(spots.path);
                    DropDarkPlatforms(spots.wrong);
                }
            }

            UpdateGuideLight(section, spots, reached + 1);
            yield return null; // wait one frame
        }
    }

    // The climb: raises the platforms just ahead of the player, and lets the darkness come after them from below.
    // Ends when the player stands on the arena at the top.
    private IEnumerator PlayClimb(LightSection section, SectionSpots spots, float moveSeconds)
    {
        int count = spots.path.Count;
        int reached = -1;                      // the farthest path platform the player stood on (-1 = none)
        int raised = 0;                        // how many path platforms were raised so far
        int dark = 0;                          // the next path platform that falls into the dark
        bool started = false;                  // true once the player stood on a platform of the climb
        bool arenaRaised = false;              // true once the arena at the top is on its way
        float chaseTimer = section.holdSeconds + section.chaseSeconds; // seconds until the next platform falls
        float raiseTimer = 0f;                 // seconds until the next platform may rise

        // The light goes to the first platforms.
        int firstVisible = Mathf.Min(section.climbAhead, count) - 1;
        StartLightMove(GetClimbCentre(spots, 0, firstVisible), GetClimbRadius(section, spots, 0, firstVisible), moveSeconds);

        while (true)
        {
            // Where is the player?
            for (int i = 0; i < raised; i++)
            {
                if (i > reached && IsPlayerOn(spots.path[i].platform)) reached = i;
            }
            bool onWrong = DropWrongPlatformUnderPlayer(spots);
            if (reached >= 0 || onWrong) started = true;
            if (started) DropLeftBehind();

            for (int i = 0; i < spots.arena.Count; i++)
            {
                if (IsPlayerOn(spots.arena[i].platform)) yield break; // at the top
            }

            // Raise the platforms ahead of the player, one shortly after another.
            raiseTimer -= Time.deltaTime;
            if (raised < count && raised <= reached + section.climbAhead && raiseTimer <= 0f)
            {
                RaisePlatform(section, spots.path[raised]);
                RaiseWrongUpTo(section, spots, raised);
                raised++;
                raiseTimer = section.secondsBetweenPlatforms;
            }
            if (raised == count && !arenaRaised)
            {
                arenaRaised = true;
                StartCoroutine(RaiseArena(section, spots.arena));
            }

            // The darkness: one platform after another, never one ahead of the player.
            if (started) chaseTimer -= Time.deltaTime;
            bool tooFarBehind = reached - dark > section.chaseMaxBehind;
            if (dark <= reached && (chaseTimer <= 0f || tooFarBehind))
            {
                Drop(spots.path[dark].platform, darkShakeSeconds);
                DropWrongUpTo(spots, dark);
                dark++;
                chaseTimer = section.chaseSeconds;
            }

            // The light glides along with the platforms that are still up.
            if (lightMove == null && raised > 0)
            {
                int first = Mathf.Min(dark, raised - 1);
                Vector3 centre = GetClimbCentre(spots, first, raised - 1);
                float radius = GetClimbRadius(section, spots, first, raised - 1);
                float part = 1f - Mathf.Exp(-3f * Time.deltaTime); // a soft follow that is the same at every frame rate
                SetLight(Vector3.Lerp(lightCentre, centre, part), Mathf.Lerp(lightRadius, radius, part));
            }

            UpdateGuideLight(section, spots, reached + 1);
            yield return null; // wait one frame
        }
    }

    // Raises the wrong platforms that belong to path platform 'index': the ones not higher than it that were not raised yet.
    private void RaiseWrongUpTo(LightSection section, SectionSpots spots, int index)
    {
        float below = float.MinValue; // the height of the path platform before it
        if (index > 0) below = spots.path[index - 1].position.y;
        for (int i = 0; i < spots.wrong.Count; i++)
        {
            float height = spots.wrong[i].position.y;
            if (height > below + 0.01f && height <= spots.path[index].position.y + 0.01f) RaisePlatform(section, spots.wrong[i]);
        }
    }

    // Drops the wrong platforms that are not higher than path platform 'index'.
    private void DropWrongUpTo(SectionSpots spots, int index)
    {
        for (int i = 0; i < spots.wrong.Count; i++)
        {
            if (spots.wrong[i].position.y <= spots.path[index].position.y + 0.01f) Drop(spots.wrong[i].platform, darkShakeSeconds);
        }
    }

    // The middle of the path platforms from number 'first' to number 'last'.
    private Vector3 GetClimbCentre(SectionSpots spots, int first, int last)
    {
        Vector3 sum = Vector3.zero;
        for (int i = first; i <= last; i++) sum += spots.path[i].position;
        return sum / (last - first + 1);
    }

    // How wide the light must be to cover those platforms.
    private float GetClimbRadius(LightSection section, SectionSpots spots, int first, int last)
    {
        Vector3 centre = GetClimbCentre(spots, first, last);
        float farthest = 0f;
        for (int i = first; i <= last; i++)
        {
            Vector3 offset = spots.path[i].position - centre;
            offset.y = 0f;
            farthest = Mathf.Max(farthest, offset.magnitude);
        }
        return farthest + section.startMargin;
    }

    // The player stands on a wrong platform: it falls. Returns true if there was one.
    private bool DropWrongPlatformUnderPlayer(SectionSpots spots)
    {
        bool onWrong = false;
        for (int i = 0; i < spots.wrong.Count; i++)
        {
            if (!IsPlayerOn(spots.wrong[i].platform)) continue;
            onWrong = true;
            if (wrongShakeSeconds > 0f) spots.wrong[i].platform.ShakeAndDrop(wrongShakeSeconds, shakeMeters, dropDepth, wrongDropSeconds);
            else spots.wrong[i].platform.DropNow(dropDepth, wrongDropSeconds); // the wrong way: it falls at once
            if (onWrongPlatform != null) onWrongPlatform.Invoke();
        }
        return onWrong;
    }

    // Drops what the player stood on at the end of the section before.
    private void DropLeftBehind()
    {
        for (int i = 0; i < leftBehind.Count; i++) Drop(leftBehind[i].platform, darkShakeSeconds);
        leftBehind.Clear();
    }

    // True while the player stands on this platform.
    private bool IsPlayerOn(RisingPlatform platform)
    {
        if (!player.IsGrounded || player.IsDead) return false;
        Bounds body = playerBody.bounds;
        Vector3 feet = new Vector3(body.center.x, body.min.y, body.center.z);
        return platform.IsUnderFeet(feet, body.extents.x, FeetTolerance);
    }

    // ---- Falling platforms ------------------------------------------------------

    // Shakes a platform and lets it fall. Does nothing if it is already on its way down.
    private void Drop(RisingPlatform platform, float shakeSeconds)
    {
        platform.ShakeAndDrop(shakeSeconds, shakeMeters, dropDepth, dropSeconds);
    }

    // Drops every platform of the list that is up but not in the light.
    private void DropDarkPlatforms(List<PlatformSpot> spots)
    {
        for (int i = 0; i < spots.Count; i++)
        {
            if (spots[i].platform.IsUp && !IsInLight(spots[i].position)) Drop(spots[i].platform, darkShakeSeconds);
        }
    }

    // Drops all the path and wrong platforms of a section, except 'keep' (null = drop all). Not the arena tiles.
    private void DropPlatforms(SectionSpots spots, PlatformSpot keep)
    {
        for (int i = 0; i < spots.path.Count; i++)
        {
            if (spots.path[i] != keep) Drop(spots.path[i].platform, darkShakeSeconds);
        }
        for (int i = 0; i < spots.wrong.Count; i++) Drop(spots.wrong[i].platform, darkShakeSeconds);
    }

    // Hides all the platforms of a section at once.
    private void HideSection(SectionSpots spots)
    {
        for (int i = 0; i < spots.path.Count; i++) spots.path[i].platform.Hide();
        for (int i = 0; i < spots.wrong.Count; i++) spots.wrong[i].platform.Hide();
        for (int i = 0; i < spots.arena.Count; i++) spots.arena[i].platform.Hide();
    }

    // ---- The lights ---------------------------------------------------------------

    // The middle of the light. part 0 = wide, 1 = fully narrowed.
    // The near side of the lit area moves from Light Start to Light End, the far side stays.
    private Vector3 GetLightCentre(LightSection section, float part)
    {
        Vector3 nearSide = Vector3.Lerp(section.lightStart.position, section.lightEnd.position, part);
        return (nearSide + section.lightEnd.position) * 0.5f;
    }

    // The radius of the light. part 0 = wide, 1 = fully narrowed.
    private float GetLightRadius(LightSection section, float part)
    {
        Vector3 length = section.lightEnd.position - section.lightStart.position;
        length.y = 0f;
        return length.magnitude * (1f - part) * 0.5f + Mathf.Lerp(section.startMargin, section.endRadius, part);
    }

    // Puts the big light above 'centre' and opens it exactly wide enough for 'radius' at that height.
    private void SetLight(Vector3 centre, float radius)
    {
        lightCentre = centre;
        lightRadius = radius;
        AimLight(sectionLight, centre, radius);
    }

    // Hangs a spotlight straight above 'centre' with a circle of 'radius' there. Colour and brightness are not touched.
    private void AimLight(Light spot, Vector3 centre, float radius)
    {
        spot.transform.SetPositionAndRotation(centre + Vector3.up * lightHeight, Quaternion.Euler(90f, 0f, 0f)); // straight down
        float angle = 2f * Mathf.Atan(radius / lightHeight) * Mathf.Rad2Deg; // the opening that makes this circle
        spot.spotAngle = angle;
        spot.innerSpotAngle = angle * sharpPart;
        spot.enabled = true;
    }

    // Is this spot inside the light we can see? The light is a cone, so lower platforms have a slightly bigger circle.
    private bool IsInLight(Vector3 spot)
    {
        float below = lightCentre.y + lightHeight - spot.y;            // how far the platform is under the light
        float radiusThere = lightRadius * below / lightHeight;         // the circle at the platform's height
        Vector3 offset = spot - lightCentre;
        offset.y = 0f;
        return offset.sqrMagnitude <= radiusThere * radiusThere;       // squared compare: no square root
    }

    // Lets the big light glide to a new place (0 seconds = it jumps there).
    private void StartLightMove(Vector3 centre, float radius, float seconds)
    {
        if (lightMove != null) StopCoroutine(lightMove);
        lightMove = null;

        if (seconds <= 0f) SetLight(centre, radius);
        else lightMove = StartCoroutine(MoveLight(centre, radius, seconds));
    }

    private IEnumerator MoveLight(Vector3 centre, float radius, float seconds)
    {
        Vector3 startCentre = lightCentre;
        float startRadius = lightRadius;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null; // wait one frame (first, so "lightMove" is already set when this ends)
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds)); // slow start and slow stop
            SetLight(Vector3.Lerp(startCentre, centre, t), Mathf.Lerp(startRadius, radius, t));
        }
        lightMove = null; // done
    }

    // Puts the guide light on the next correct platform, but only if that one is in Guided Platforms (a fork).
    private void UpdateGuideLight(LightSection section, SectionSpots spots, int next)
    {
        if (guideLight == null) return;

        bool show = next < spots.path.Count && spots.path[next].platform.IsUp && IsGuided(section, spots.path[next].platform);
        if (!show)
        {
            guideLight.enabled = false;
            return;
        }

        Vector3 target = spots.path[next].position;
        if (guideLight.enabled) // already on: glide to the next platform
        {
            Vector3 now = guideLight.transform.position - Vector3.up * lightHeight;
            target = Vector3.MoveTowards(now, target, guideSpeed * Time.deltaTime);
        }
        AimLight(guideLight, target, guideRadius);
    }

    // Is this platform in the section's Guided Platforms list?
    private bool IsGuided(LightSection section, RisingPlatform platform)
    {
        if (section.guidedPlatforms == null) return false;
        for (int i = 0; i < section.guidedPlatforms.Length; i++)
        {
            if (section.guidedPlatforms[i] == platform) return true;
        }
        return false;
    }

    private void SwitchRunLightsOff()
    {
        if (sectionLight != null) sectionLight.enabled = false;
        if (guideLight != null) guideLight.enabled = false;
    }

    private void SwitchBossSpotsOff()
    {
        if (bossSpots == null) return;
        for (int i = 0; i < bossSpots.Length; i++)
        {
            if (bossSpots[i] != null) bossSpots[i].enabled = false;
        }
    }

    // ---- Darkness -------------------------------------------------------------------

    // Slowly makes the scene dark (1) or normal (0).
    private IEnumerator FadeDarkness(float target)
    {
        float start = darkness;
        float elapsed = 0f;
        while (elapsed < darkenSeconds)
        {
            elapsed += Time.deltaTime;
            SetDarkness(Mathf.Lerp(start, target, elapsed / darkenSeconds));
            yield return null; // wait one frame
        }
        SetDarkness(target);
    }

    // 0 = the normal scene, 1 = as dark as set in the Inspector.
    private void SetDarkness(float value)
    {
        darkness = value;
        for (int i = 0; i < normalIntensities.Length; i++)
        {
            if (dimmedLights[i].light == null) continue;
            dimmedLights[i].light.intensity = normalIntensities[i] * Mathf.Lerp(1f, dimmedLights[i].brightness, value);
        }

        float ambient = Mathf.Lerp(1f, ambientBrightness, value);
        RenderSettings.ambientSkyColor = normalSky * ambient;
        RenderSettings.ambientEquatorColor = normalEquator * ambient;
        RenderSettings.ambientGroundColor = normalGround * ambient;
        RenderSettings.fogColor = normalFog * ambient;
        RenderSettings.reflectionIntensity = normalReflection * Mathf.Lerp(1f, reflectionBrightness, value);
    }

    // ---- The arena fight --------------------------------------------------------------

    // Brings the enemies out one after another and waits until all of them are dead.
    // Meanwhile the light narrows toward Arena Light End, and tiles that are no longer in it shake and fall.
    private IEnumerator FightOnArena(LightSection section, List<PlatformSpot> tiles)
    {
        enemies.Clear();
        enemyHealth.Clear();

        int count = 0;
        if (section.enemySpawnPoints != null) count = section.enemySpawnPoints.Length;
        for (int i = 0; i < count; i++)
        {
            SpawnEnemy(section, section.enemySpawnPoints[i]);
            if (secondsBetweenEnemies > 0f) yield return new WaitForSeconds(secondsBetweenEnemies);
        }

        float holdLeft = section.arenaHoldSeconds; // the light still covers everything for this long
        float narrowTime = 0f;                     // seconds the light has been narrowing
        while (CountLivingEnemies(tiles[0].position.y) > 0)
        {
            if (section.arenaLightEnd != null && lightMove == null) // the light has arrived over the arena
            {
                if (holdLeft > 0f) holdLeft -= Time.deltaTime;
                else
                {
                    narrowTime += Time.deltaTime;
                    float part = Mathf.Clamp01(narrowTime / section.arenaShrinkSeconds); // 0 = the whole arena, 1 = only the end
                    SetLight(Vector3.Lerp(section.lightEnd.position, section.arenaLightEnd.position, part),
                             Mathf.Lerp(section.endRadius, section.arenaEndRadius, part));
                    DropDarkPlatforms(tiles);
                }
            }
            yield return null; // wait one frame, then look again
        }

        yield return new WaitForSeconds(pauseAfterFightSeconds);
        enemies.Clear();
        enemyHealth.Clear();
    }

    // Makes one enemy at 'point' and lets it climb out of the arena.
    private void SpawnEnemy(LightSection section, Transform point)
    {
        if (point == null || section.enemyPrefabs == null || section.enemyPrefabs.Length == 0) return;
        GameObject prefab = section.enemyPrefabs[Random.Range(0, section.enemyPrefabs.Length)];
        if (prefab == null) return;

        Quaternion rotation = point.rotation;
        Vector3 toPlayer = player.transform.position - point.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.0001f) rotation = Quaternion.LookRotation(toPlayer, Vector3.up); // look at the player

        if (waitingRoom == null) // made once, the first time it is needed
        {
            GameObject room = new GameObject("Light Run Waiting Room");
            room.SetActive(false); // things inside a switched-off object don't start (no Awake yet)
            waitingRoom = room.transform;
        }
        GameObject enemy = Instantiate(prefab, point.position, rotation, waitingRoom);
        if (enemyScale > 0f) enemy.transform.localScale = new Vector3(enemyScale, enemyScale, enemyScale); // resize it before its scripts start
        enemy.transform.SetParent(null, true); // out into the scene: now its scripts start
        RiseFromGround.Begin(enemy, enemyRiseDepth, enemyRiseSeconds);

        EnemyAI ai = enemy.GetComponentInChildren<EnemyAI>();
        if (ai != null) ai.SetAlwaysChase(true); // it always chases the player

        enemies.Add(enemy);
        enemyHealth.Add(enemy.GetComponentInChildren<Damageable>());
    }

    // How many enemies are still alive? One that fell off the arena is removed and counts as dead,
    // so the fight can never get stuck.
    private int CountLivingEnemies(float arenaHeight)
    {
        float fallDepth = Mathf.Max(enemyFallDepth, enemyRiseDepth + 0.5f); // a rising enemy is under the arena too
        int living = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] == null) continue;                                    // destroyed = dead
            if (enemyHealth[i] == null || enemyHealth[i].IsDead) continue;       // dead (its death animation still plays)
            if (enemies[i].transform.position.y < arenaHeight - fallDepth)       // fell off
            {
                Destroy(enemies[i]);
                enemies[i] = null;
                continue;
            }
            living++;
        }
        return living;
    }

    private void RemoveEnemies()
    {
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null) Destroy(enemies[i]);
        }
        enemies.Clear();
        enemyHealth.Clear();
    }

    // ---- Setup helpers ------------------------------------------------------------------

    // Where the light ends during the fight. Without an Arena Light End it is the section's own Light End.
    private Transform GetArenaLightEnd(LightSection section)
    {
        if (section.arenaLightEnd != null) return section.arenaLightEnd;
        return section.lightEnd;
    }

    // The player comes back at the end of the arena light, so there must be a tile under that spot that never falls.
    private void CheckArena(LightSection section, List<PlatformSpot> tiles)
    {
        if (tiles.Count == 0 || section.lightEnd == null) return; // no arena, or already reported

        Vector3 end = GetArenaLightEnd(section).position;
        for (int i = 0; i < tiles.Count; i++)
        {
            Vector3 offset = tiles[i].position - end;
            offset.y = 0f;
            if (offset.magnitude <= 1.5f) return; // found one (the smallest allowed end radius is 1.5 too)
        }
        Debug.LogWarning(name + ": " + section.label + " has no arena tile under the end of the arena light, so the player would fall there.", this);
    }

    // Something the run can't work without is missing.
    private void Problem(string message)
    {
        usable = false;
        Debug.LogError(name + ": " + message, this);
    }

    // Remembers the spots of a list of platforms. Empty boxes are skipped with a warning.
    private void AddSpots(RisingPlatform[] source, List<PlatformSpot> spots, string label, List<RisingPlatform> allPlatforms)
    {
        if (source == null) return;
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] == null)
            {
                Debug.LogWarning(name + ": " + label + " has an empty platform box.", this);
                continue;
            }
            spots.Add(MakeSpot(source[i], allPlatforms));
        }
    }

    // Remembers where one platform was placed.
    private PlatformSpot MakeSpot(RisingPlatform platform, List<RisingPlatform> allPlatforms)
    {
        PlatformSpot spot = new PlatformSpot();
        spot.platform = platform;
        spot.position = platform.transform.position;
        spot.rotation = platform.transform.rotation;
        if (!allPlatforms.Contains(platform)) allPlatforms.Add(platform); // each platform only once in the list
        return spot;
    }

    // OnDestroy runs when this object goes away. If only the object is removed, the scene gets its light back.
    // When the whole scene closes there is nothing to put back (every scene loads its own light).
    private void OnDestroy()
    {
        if (gameObject.scene.isLoaded && normalIntensities != null && darkness > 0f) SetDarkness(0f);
    }

    // Scene view (select this object): the wide light in yellow and the narrow light in red, and the last circle of a fight in blue.
    private void OnDrawGizmosSelected()
    {
        if (sections == null) return;
        for (int i = 0; i < sections.Length; i++)
        {
            if (sections[i] == null || sections[i].lightStart == null || sections[i].lightEnd == null) continue;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(GetLightCentre(sections[i], 0f), GetLightRadius(sections[i], 0f));
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(GetLightCentre(sections[i], 1f), GetLightRadius(sections[i], 1f));
            if (sections[i].arenaLightEnd == null) continue;
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(sections[i].arenaLightEnd.position, sections[i].arenaEndRadius);
        }
    }
}
