using System.Collections;          // gives us IEnumerator, for coroutines (code that runs over several frames)
using System.Collections.Generic;  // gives us List
using Unity.Cinemachine;           // gives us CinemachineCamera / CinemachineCore, so the camera follows a teleport smoothly
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, Transform, Vector3, etc.)
using UnityEngine.Events;          // gives us UnityEvent (the event lists you can fill in the Inspector)
using UnityEngine.SceneManagement; // gives us SceneManager, for the scene name and loading the next scene

// BOSS ROUND FIGHT
// Runs the boss fight of the "BossLevel" scene (the level after Level 3). There are no memories in this level.
//
// The fight:
//   1. INTRO   : BossIntro plays a short camera scene of the boss (skipped when the player retries after dying).
//   2. ROUND   : the boss raises platforms out of the ground, one after another, along this round's path.
//                The path leads to the boss (flat or climbing, see BossPlatformPath).
//   3. HIT     : the player reaches the boss and hits it (sword or stomp, through BossHitTarget).
//   4. KNOCKBACK: the boss swings (attack animation) and throws the player in a big arc back to the start, the platforms sink, and the NEXT
//                round starts there. It is harder:
//                faster platforms, platforms that sink again after a while, a longer / higher path, enemies...
//   5. After the hit in the LAST round the boss is defeated (event + optional next scene).
//
// Platforms: a path child WITH a RisingPlatform (placed by hand in the scene) is raised itself, with its own size.
// A path child WITHOUT one (an empty spot) gets a copy of the Platform Prefab.
//
// Falling off the path costs health (Fall Damage) and puts the player back at the start of the round.
// The platforms keep going where they were (they don't start rising from the beginning again).
// Extra enemies: put EnemySpawnTrigger zones in the scene. They are reset with every round (enemies removed, zone armed again).
// Dying (enemies) reloads the scene, but the fight continues from the round the player was in (a checkpoint).
//
// Light run: a round with a "Light Run" (BossLightRun) does not raise its path. That script runs the round's platforms instead.
//
// All numbers of a round are set in the "Rounds" list below, so you can tune the fight without touching code.

public class BossRoundFight : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    // Everything about ONE round. [System.Serializable] lets Unity show it as a foldout in the Inspector.
    [System.Serializable]
    public class BossRound
    {
        [Tooltip("Just a name to find the round in the list (e.g. Round 1 - easy).")]
        public string label = "Round";

        [Header("Places")]
        [Tooltip("The spots where the platforms rise this round (a BossPlatformPath object with children).")]
        public BossPlatformPath path;
        [Tooltip("Where the player starts this round (and goes back to after falling). Empty = where they are.")]
        public Transform playerStartPoint;
        [Tooltip("Optional. The boss moves here when the round starts (e.g. higher every round). Empty = stays.")]
        public Transform bossPoint;

        [Header("Light run (optional)")]
        [Tooltip("Drag a BossLightRun here to play this round as a light run. The path and the platform and enemy numbers below are then not used. " +
                 "Empty = a normal round.")]
        public BossLightRun lightRun;

        [Header("Platforms (smaller numbers = harder)")]
        [Tooltip("Seconds between one platform rising and the next one.")]
        [Min(0f)] public float secondsBetweenPlatforms = 1f;
        [Tooltip("Seconds the warning marker shows before a platform rises.")]
        [Min(0f)] public float warningSeconds = 0.6f;
        [Tooltip("Seconds a platform needs to come up out of the ground (and to sink back).")]
        [Min(0.05f)] public float riseSeconds = 0.5f;
        [Tooltip("0 = platforms stay up until the round ends. More than 0 = each platform sinks again after this many " +
                 "seconds and the path keeps rising again from the start (a death run: don't stop!).")]
        [Min(0f)] public float platformLifetimeSeconds = 0f;
        [Tooltip("Only with a lifetime: the pause before the path starts rising again from the first platform.")]
        [Min(0f)] public float pauseBeforeRepeatSeconds = 1f;

        [Header("Enemies (optional)")]
        [Tooltip("Enemy prefabs (EnemyAI + Damageable). One is picked at random for each enemy.")]
        public GameObject[] enemyPrefabs;
        [Tooltip("How many enemies appear on the path platforms after the path has risen.")]
        [Min(0)] public int enemyCount = 0;

        [Header("Knockback after the hit")]
        [Tooltip("How high the throw arc goes above its higher end (meters). The player always lands on the next round's start point.")]
        [Min(0f)] public float knockbackHeight = 3f;
        [Tooltip("How long the player is in the air during the throw (seconds).")]
        [Min(0.2f)] public float knockbackFlightSeconds = 1.2f;

        [Header("Events (music / lights / sound for this round)")]
        public UnityEvent onRoundStarted;
    }

    // The platforms of ONE round, worked out once in Start. Number i in each array is path child number i.
    // The spots are saved because a hand-placed platform moves away from its spot when it rises and sinks.
    private class RoundPath
    {
        public RisingPlatform[] platforms; // the platform to raise: the hand-placed one, or a prefab copy
        public Vector3[] spots;            // where it ends up
        public Quaternion[] rotations;     // how it is turned
    }

    // The steps of the fight. "enum" = a list of named choices.
    private enum FightState { Waiting, Intro, Fighting, Knockback, Defeated }

    [Header("References")]
    [Tooltip("The boss object (it is moved to each round's Boss Point and turns to face the player).")]
    [SerializeField] private Transform boss;
    [Tooltip("The part of the boss that turns to face the player (the model + its hitbox), WITHOUT the platform it stands on. " +
             "Empty = the whole boss object turns (then the platform turns too).")]
    [SerializeField] private Transform bossTurnPart;
    [Tooltip("Optional. The boss's Animator, for the hit / defeat triggers below.")]
    [SerializeField] private Animator bossAnimator;
    [Tooltip("Optional. The intro played before the first round.")]
    [SerializeField] private BossIntro intro;
    [Tooltip("ON = the intro plays before the first round. OFF = the fight starts right away (intro switched off for now).")]
    [SerializeField] private bool playIntro = false;
    [Tooltip("The platform prefab (it needs a RisingPlatform component and a solid collider).")]
    [SerializeField] private RisingPlatform platformPrefab;

    [Header("Rounds (in order, each one harder)")]
    [SerializeField] private BossRound[] rounds;

    [Header("Fight")]
    [Tooltip("Seconds to wait after the intro (or after the scene loads) before the first round starts.")]
    [SerializeField, Min(0f)] private float startDelaySeconds = 0.5f;
    [Tooltip("How far under the ground a platform starts before it rises (meters).")]
    [SerializeField, Min(0.1f)] private float riseDepth = 3f;
    [Tooltip("If the player falls this far below their round start point, the round restarts.")]
    [SerializeField, Min(0.5f)] private float fallDepth = 5f;
    [Tooltip("Damage the player takes every time they fall off the path (0 = no damage).")]
    [SerializeField, Min(0f)] private float fallDamage = 1f;
    [Tooltip("Optional. The screen fade used when the player falls. Empty = one is made automatically.")]
    [SerializeField] private ScreenFader fader;
    [Tooltip("How dark the screen gets after a fall (0 = not at all, 1 = fully black).")]
    [SerializeField, Range(0f, 1f)] private float fallFadeDarkness = 1f;
    [Tooltip("Seconds the screen takes to go dark after the player falls.")]
    [SerializeField, Min(0f)] private float fallFadeOutSeconds = 0.4f;
    [Tooltip("Seconds the screen stays dark while the player is moved back.")]
    [SerializeField, Min(0f)] private float fallFadeHoldSeconds = 0.15f;
    [Tooltip("Seconds the screen takes to clear again after the player is back at the start.")]
    [SerializeField, Min(0f)] private float fallFadeInSeconds = 0.6f;
    [Tooltip("Seconds to wait after the player LANDS from the boss's throw, before the next round's platforms start.")]
    [SerializeField, Min(0f)] private float knockbackSeconds = 0.5f;
    [Tooltip("ON = the boss always turns to look at the player.")]
    [SerializeField] private bool bossFacesPlayer = true;
    [SerializeField, Min(0f)] private float bossTurnDegreesPerSecond = 120f;

    [Header("Boss animation triggers (empty = none)")]
    [SerializeField] private string hitTrigger = "Hit";
    [Tooltip("Seconds the boss reacts to the hit, before it swings back (or falls, after the last hit).")]
    [SerializeField, Min(0f)] private float hitReactSeconds = 0.6f;
    [Tooltip("Played at the start of every round.")]
    [SerializeField] private string roarTrigger = "Roar";
    [Tooltip("Seconds the boss stands at its place before it roars.")]
    [SerializeField, Min(0f)] private float roarDelaySeconds = 0.3f;
    [SerializeField] private string defeatTrigger = "Defeat";
    [Tooltip("Played when the boss throws the player back (an attack swing). Empty = only the Hit animation.")]
    [SerializeField] private string throwTrigger = "Attack";
    [Tooltip("Seconds between the start of the attack swing and the moment the player flies (the swing 'connects').")]
    [SerializeField, Min(0f)] private float throwWindupSeconds = 0.8f; // the clown's attack_4 swing hits at about 0.8 s

    [Header("Boss moving to the next Boss Point (sinks into the ground, rises at the new point)")]
    [Tooltip("How deep the boss sinks before it comes up at the next Boss Point (meters). At least the boss's height.")]
    [SerializeField, Min(0f)] private float bossSinkDepthMeters = 8f;
    [Tooltip("How long sinking down takes (seconds). 0 = the boss jumps there at once, like before.")]
    [SerializeField, Min(0f)] private float bossSinkSeconds = 0.8f;
    [Tooltip("How long the boss stays under the ground before rising (seconds).")]
    [SerializeField, Min(0f)] private float bossWaitUnderSeconds = 0.2f;
    [Tooltip("How long rising up at the new Boss Point takes (seconds).")]
    [SerializeField, Min(0.01f)] private float bossRiseSeconds = 0.8f;

    [Header("Enemies rising out of the ground (round enemies)")]
    [Tooltip("How far under the ground the round's enemies start (meters). 0 = they just appear.")]
    [SerializeField, Min(0f)] private float enemyRiseDepth = 2f;
    [Tooltip("How long their climb out of the ground takes (seconds).")]
    [SerializeField, Min(0.05f)] private float enemyRiseSeconds = 1f;

    [Header("After the boss is defeated")]
    [Tooltip("Scene to load after the boss is defeated (e.g. an ending). Empty = stay. It must be in the Build Profiles scene list.")]
    [SerializeField] private string nextSceneName = "";
    [SerializeField, Min(0f)] private float nextSceneDelaySeconds = 3f;

    [Header("Events (hook UI / sound / effects here)")]
    [Tooltip("Fires every time the boss is hit and throws the player back.")]
    [SerializeField] private UnityEvent onBossHit;
    [Tooltip("Fires when the boss roars at the start of a round.")]
    [SerializeField] private UnityEvent onRoar;
    [Tooltip("Fires once, when the last round is won.")]
    [SerializeField] private UnityEvent onDefeated;

    // CHECKPOINT: "static" values live outside the scene, so they survive the reload after the player dies.
    private static string checkpointScene = ""; // the scene the checkpoint belongs to
    private static int checkpointRound;         // the round to continue from
    private static bool checkpointAtTop;        // true = continue on the last arena of that round's light run

    private List<RisingPlatform> platforms = new List<RisingPlatform>(); // every platform of the fight (hand-placed ones and copies)
    private RoundPath[] roundPaths;                             // one per round: which platforms rise and where (filled in Start)
    private List<GameObject> spawnedEnemies = new List<GameObject>(); // enemies of the current round
    private PlayerController player;                            // the scene's player (found in Start)
    private CharacterController playerBody;                     // the player's body, switched off during the throw (found in Start)
    private Damageable playerHealth;                           // the player's health, hurt when they fall (found in Start)
    private List<Transform> cameraTargets = new List<Transform>(); // what the cameras follow on the player (found in Start)
    private Coroutine pathRoutine;                              // the running "raise the path" coroutine (null = none)
    private EnemySpawnTrigger[] spawnTriggers;                  // the enemy spawn zones in the scene (found in Start), reset with the round

    private FightState state = FightState.Waiting;
    private int roundIndex;              // the round being fought now
    private bool playerDied;             // true once the player died in this scene (so the checkpoint is kept)
    private bool returningFromFall;      // true while the fall fade + teleport is running (so it doesn't start twice)

    // Static values could survive into the next Play session in the Editor. Clear them when Play starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearCheckpointOnPlay()
    {
        checkpointScene = "";
        checkpointRound = 0;
        checkpointAtTop = false;
    }

    // ---- Setup ----------------------------------------------------------------

    // Start runs once, after every Awake (so the player has set PlayerController.Current by now).
    private void Start()
    {
        if (rounds == null || rounds.Length == 0 || platformPrefab == null)
        {
            Debug.LogError(name + ": add at least one Round and a Platform Prefab.", this);
            enabled = false; // nothing to run
            return;
        }

        player = PlayerController.Current;
        if (player == null) Debug.LogWarning(name + ": can't find the player. Is the Player prefab in this scene?", this);
        else
        {
            playerBody = player.GetComponent<CharacterController>();
            playerHealth = player.GetComponentInChildren<Damageable>(); // the Damageable on the player (or a child)
            FindCameraTargets();
        }

        CreatePlatforms();
        if (fader == null) fader = gameObject.AddComponent<ScreenFader>(); // no fader dragged in: make one on this object
        spawnTriggers = FindObjectsByType<EnemySpawnTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None); // only once

        // Retrying after dying in this same scene: continue from the saved round and skip the intro.
        string sceneName = SceneManager.GetActiveScene().name;
        int firstRound = 0;
        bool showIntro = playIntro; // the Inspector switch above decides first
        if (checkpointScene == sceneName && checkpointRound > 0 && checkpointRound < rounds.Length)
        {
            firstRound = checkpointRound;
            showIntro = false;      // a retry after dying never shows the intro again
        }

        StartCoroutine(BeginFight(firstRound, showIntro));
    }

    // Prepares the platforms of every round ONCE, all hidden. Nothing is created or destroyed during the fight
    // (no stutter from Instantiate / garbage).
    private void CreatePlatforms()
    {
        List<RisingPlatform> copies = new List<RisingPlatform>(); // the prefab copies, shared by all rounds (the "pool")
        roundPaths = new RoundPath[rounds.Length];

        for (int r = 0; r < rounds.Length; r++)
        {
            if (rounds[r].lightRun != null) // a light run raises its own platforms, so this round has no path to raise
            {
                roundPaths[r] = BuildRoundPath(null, copies);
                rounds[r].lightRun.Setup(platforms); // remembers its spots and adds its platforms to our list
            }
            else roundPaths[r] = BuildRoundPath(rounds[r].path, copies);
        }

        // Hide them only after every spot was saved.
        for (int i = 0; i < platforms.Count; i++)
        {
            platforms[i].Hide();
        }

        // A platform can only appear if its path object is on. Its platforms were just hidden, so nothing flashes up.
        for (int r = 0; r < rounds.Length; r++)
        {
            BossPlatformPath path = rounds[r].path;
            if (path == null) continue;
            path.gameObject.SetActive(true);
            if (!path.gameObject.activeInHierarchy)
            {
                Debug.LogWarning(name + ": a parent of " + path.name + " is switched off, so hand-placed platforms in it can't rise.", path);
            }
        }
    }

    // Finds the platform, spot and rotation for every child of 'path'. No path = empty arrays.
    private RoundPath BuildRoundPath(BossPlatformPath path, List<RisingPlatform> copies)
    {
        int count = 0;
        if (path != null) count = path.Count;

        RoundPath result = new RoundPath();
        result.platforms = new RisingPlatform[count];
        result.spots = new Vector3[count];
        result.rotations = new Quaternion[count];

        int copiesUsed = 0; // how many prefab copies this round needs so far
        for (int i = 0; i < count; i++)
        {
            result.spots[i] = path.GetPoint(i);
            result.rotations[i] = path.GetRotation(i);

            // Placed by hand? GetComponent also works on a switched-off object. Then this exact object is used.
            RisingPlatform platform = path.transform.GetChild(i).GetComponent<RisingPlatform>();

            if (platform == null) // only an empty spot: use a prefab copy
            {
                if (copiesUsed >= copies.Count) copies.Add(CreateCopy(copies.Count + 1)); // no free copy left: make one more
                platform = copies[copiesUsed];
                copiesUsed++;
            }

            result.platforms[i] = platform;
            if (!platforms.Contains(platform)) platforms.Add(platform); // each platform only once in the list
        }

        return result;
    }

    // Makes one copy of the platform prefab.
    private RisingPlatform CreateCopy(int number)
    {
        RisingPlatform copy = Instantiate(platformPrefab, transform); // a child of this object, to keep the Hierarchy tidy
        copy.name = "Boss Platform " + number;
        return copy;
    }

    // Plays the intro (if wanted), waits a moment, then starts the first round.
    private IEnumerator BeginFight(int firstRound, bool playIntro)
    {
        if (playIntro && intro != null)
        {
            state = FightState.Intro;
            yield return StartCoroutine(intro.Play(player)); // wait until the intro is over
        }

        yield return new WaitForSeconds(startDelaySeconds);
        StartRound(firstRound, firstRound > 0); // the first round starts where the player already stands (no teleport);
                                                // a retry from a later round puts them at that round's start
    }

    // ---- Every frame ----------------------------------------------------------

    // Update runs every frame: remember if the player died, turn the boss, and check for falling.
    private void Update()
    {
        if (player == null) return;

        if (player.IsDead) playerDied = true;

        // Reached the last arena of a light run: dying there continues from there.
        if (state == FightState.Fighting && rounds[roundIndex].lightRun != null && rounds[roundIndex].lightRun.AtTheTop) checkpointAtTop = true;

        if (bossFacesPlayer && boss != null && state != FightState.Defeated) TurnBossTowardsPlayer();

        // Fell off the path during a round: back to the start of the round.
        if (state == FightState.Fighting && !player.IsDead && !returningFromFall && player.transform.position.y < FallLimitY())
        {
            StartCoroutine(ReturnAfterFall());
        }
    }

    // The height under which the player counts as "fallen" this round.
    private float FallLimitY()
    {
        BossLightRun lightRun = rounds[roundIndex].lightRun;
        if (lightRun != null && lightRun.HasRespawnPoint) return lightRun.RespawnPosition.y - fallDepth; // measured from the arena

        Transform start = rounds[roundIndex].playerStartPoint;
        if (start != null) return start.position.y - fallDepth;
        return boss.position.y - fallDepth - 10f; // no start point: a generous limit under the boss
    }

    // Turns the boss a little toward the player (only around the up axis, so it never tips over).
    // Only the "Boss Turn Part" turns, so the platform under the boss stays still.
    private void TurnBossTowardsPlayer()
    {
        Transform turner = bossTurnPart;
        if (turner == null) turner = boss; // no turn part set: turn the whole boss

        Vector3 toPlayer = player.transform.position - turner.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.0001f) return; // standing on the same spot: no direction

        Quaternion target = Quaternion.LookRotation(toPlayer, Vector3.up);
        turner.rotation = Quaternion.RotateTowards(turner.rotation, target, bossTurnDegreesPerSecond * Time.deltaTime);
    }

    // ---- Rounds ---------------------------------------------------------------

    // Starts round 'index': resets the platforms, places the boss (and the player if 'movePlayer'), and raises the path.
    private void StartRound(int index, bool movePlayer)
    {
        roundIndex = index;
        BossRound round = rounds[index];

        // Died on the last arena of this round's light run: start there again (only on a retry).
        bool atTop = movePlayer && checkpointAtTop && round.lightRun != null;
        checkpointAtTop = atTop;

        // Save the checkpoint, so dying continues from this round.
        checkpointScene = SceneManager.GetActiveScene().name;
        checkpointRound = index;

        ResetRoundObjects();
        if (movePlayer) PlacePlayerAtStart(round);
        // Move the boss to this round's Boss Point. The first round is skipped: there the boss stays
        // exactly where it was placed by hand in the scene.
        float roarWait = roarDelaySeconds; // how long until the boss roars
        if (index > 0 && round.bossPoint != null && boss != null)
        {
            // After a hit (the player was just thrown): the boss sinks and rises at the new point.
            // A retry after dying (movePlayer = true): it is simply put there.
            if (!movePlayer && bossSinkSeconds > 0f)
            {
                StartCoroutine(MoveBossUnderground(round.bossPoint.position, round.bossPoint.rotation));
                roarWait += bossSinkSeconds + bossWaitUnderSeconds + bossRiseSeconds; // first it has to come up there
            }
            else boss.SetPositionAndRotation(round.bossPoint.position, round.bossPoint.rotation);
        }

        if (Application.isEditor) Debug.Log(name + ": " + round.label + " (" + (index + 1) + "/" + rounds.Length + ") started.", this);
        if (round.onRoundStarted != null) round.onRoundStarted.Invoke();

        state = FightState.Fighting;
        if (!atTop) StartCoroutine(RoarAtRoundStart(index, roarWait)); // at the top the light run lets it roar
        if (round.lightRun != null)
        {
            round.lightRun.Begin(player, playerBody, atTop); // the light run raises its own platforms
            if (atTop) PlacePlayerAtStart(round);            // now the arena is there: put the player on it
        }
        else pathRoutine = StartCoroutine(RaisePath(round));
    }

    // The boss roars when it stands at its place. Not if the round is already over by then.
    private IEnumerator RoarAtRoundStart(int index, float wait)
    {
        yield return new WaitForSeconds(wait);
        if (state != FightState.Fighting || roundIndex != index) yield break;
        if (bossAnimator != null && !string.IsNullOrEmpty(roarTrigger)) bossAnimator.SetTrigger(roarTrigger);
        if (onRoar != null) onRoar.Invoke();
    }

    // The player fell: they lose some health, the screen slowly goes dark, they are moved back to the round's
    // start point, and the screen slowly clears again.
    // The platforms, the rising path and the enemies are NOT reset: everything carries on where it was.
    // (Only a light run raises the platforms of the current stretch again.)
    private IEnumerator ReturnAfterFall()
    {
        returningFromFall = true;

        if (fallDamage > 0f && playerHealth != null)
        {
            playerHealth.TakeFallDamage(fallDamage); // the fall hurts (the red flash waits until the player is back)
        }

        yield return StartCoroutine(fader.FadeTo(fallFadeDarkness, fallFadeOutSeconds)); // slowly darker (the player keeps falling)

        bool dead = player.IsDead || (playerHealth != null && playerHealth.IsDead);
        if (dead)
        {
            returningFromFall = false;
            yield break; // that was the last health: the screen stays dark and the death screen takes over
        }

        PlacePlayerAtStart(rounds[roundIndex]);                   // back to the start, while the screen is dark
        if (rounds[roundIndex].lightRun != null) rounds[roundIndex].lightRun.RestartAfterFall(); // its platforms start again
        if (fallFadeHoldSeconds > 0f) yield return new WaitForSeconds(fallFadeHoldSeconds);
        yield return StartCoroutine(fader.FadeTo(0f, fallFadeInSeconds)); // slowly clear again

        // Now the player is back on the path and can be seen, so play the red flash.
        if (fallDamage > 0f && playerHealth != null) playerHealth.PlayFlash();

        returningFromFall = false;
    }

    // Stops every light run: its lights and enemies go away. Does nothing if none is running.
    private void StopLightRuns()
    {
        for (int i = 0; i < rounds.Length; i++)
        {
            if (rounds[i].lightRun != null) rounds[i].lightRun.StopRun();
        }
    }

    // Stops the path, hides every platform at once and removes this round's enemies.
    private void ResetRoundObjects()
    {
        StopLightRuns();
        if (pathRoutine != null) StopCoroutine(pathRoutine);
        pathRoutine = null;

        for (int i = 0; i < platforms.Count; i++)
        {
            platforms[i].Hide();
        }

        ClearEnemies();
    }

    // Moves the player to the round's start point (if it has one).
    private void PlacePlayerAtStart(BossRound round)
    {
        if (player == null || round.playerStartPoint == null) return;
        if (round.lightRun != null && round.lightRun.HasRespawnPoint) // an arena was reached: back to its middle
        {
            TeleportPlayer(round.lightRun.RespawnPosition, round.playerStartPoint.rotation);
            return;
        }
        TeleportPlayer(round.playerStartPoint.position, round.playerStartPoint.rotation);
    }

    // Moves the player instantly AND tells the cameras, so they jump along instead of swinging across the level.
    // (PlayerController.Teleport also gives back the jumps and dashes.)
    private void TeleportPlayer(Vector3 position, Quaternion rotation)
    {
        Vector3 delta = position - player.transform.position; // how far the player moves
        player.Teleport(position, rotation);

        for (int i = 0; i < cameraTargets.Count; i++)
        {
            CinemachineCore.OnTargetObjectWarped(cameraTargets[i], delta); // "this target jumped by delta": the camera jumps with it
        }
    }

    // Finds the objects on the player that the Cinemachine cameras follow or look at (once, in Start).
    private void FindCameraTargets()
    {
        CinemachineCamera[] cameras = FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            AddCameraTarget(cameras[i].Follow);
            AddCameraTarget(cameras[i].LookAt);
        }
    }

    // Adds a camera target to the list if it is the player (or part of it) and not already in the list.
    private void AddCameraTarget(Transform target)
    {
        if (target == null || !target.IsChildOf(player.transform)) return;
        if (!cameraTargets.Contains(target)) cameraTargets.Add(target);
    }

    // Raises the platforms of the path one after another. With a lifetime it keeps repeating (death run).
    private IEnumerator RaisePath(BossRound round)
    {
        if (round.path == null || round.path.Count == 0)
        {
            Debug.LogWarning(name + ": " + round.label + " has no path (or the path has no children).", this);
            yield break;
        }

        RoundPath roundPath = roundPaths[roundIndex]; // this round's platforms and spots (saved in Start)
        int count = roundPath.platforms.Length;
        bool enemiesSpawned = false;

        while (true) // stops when the coroutine is stopped (hit, fall, defeat)
        {
            for (int i = 0; i < count; i++)
            {
                RisingPlatform platform = roundPath.platforms[i]; // hand-placed or a copy
                if (!platform.IsInUse) // still up from the last pass? leave it
                {
                    platform.Rise(roundPath.spots[i], roundPath.rotations[i], riseDepth,
                                  round.warningSeconds, round.riseSeconds, round.platformLifetimeSeconds);
                }

                if (round.secondsBetweenPlatforms > 0f) yield return new WaitForSeconds(round.secondsBetweenPlatforms);
            }

            // The whole path is coming up: put the enemies on it (once per round try).
            if (!enemiesSpawned)
            {
                enemiesSpawned = true;
                yield return new WaitForSeconds(round.warningSeconds + round.riseSeconds); // wait until the last platform is up
                SpawnEnemies(round);
            }

            if (round.platformLifetimeSeconds <= 0f) yield break; // platforms stay up: nothing more to do
            yield return new WaitForSeconds(round.pauseBeforeRepeatSeconds);
        }
    }

    // ---- Enemies --------------------------------------------------------------

    // Puts this round's enemies on random path platforms (never on the first one, where the player begins).
    private void SpawnEnemies(BossRound round)
    {
        if (round.enemyCount <= 0 || round.enemyPrefabs == null || round.enemyPrefabs.Length == 0) return;

        RoundPath roundPath = roundPaths[roundIndex]; // the saved spots
        int count = roundPath.spots.Length;
        for (int i = 0; i < round.enemyCount; i++)
        {
            GameObject prefab = round.enemyPrefabs[Random.Range(0, round.enemyPrefabs.Length)];
            if (prefab == null) continue;

            int spot = 0;
            if (count > 1) spot = Random.Range(1, count); // 1..count-1, so the first platform stays free
            Vector3 position = roundPath.spots[spot] + Vector3.up * 0.05f; // a tiny lift so it doesn't start inside the platform

            Quaternion rotation = Quaternion.identity;
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.0001f) rotation = Quaternion.LookRotation(toPlayer, Vector3.up); // look at the player
            }

            GameObject enemy = Instantiate(prefab, position, rotation);   // made on the platform first...
            RiseFromGround.Begin(enemy, enemyRiseDepth, enemyRiseSeconds); // ...then it climbs up out of the ground
            spawnedEnemies.Add(enemy);
        }
    }

    // Removes every enemy of this round (dead ones are already null), and resets the spawn trigger zones
    // so their enemies disappear too and they work again.
    private void ClearEnemies()
    {
        for (int i = 0; i < spawnedEnemies.Count; i++)
        {
            if (spawnedEnemies[i] != null) Destroy(spawnedEnemies[i]);
        }
        spawnedEnemies.Clear();

        if (spawnTriggers == null) return;
        for (int i = 0; i < spawnTriggers.Length; i++)
        {
            if (spawnTriggers[i] != null) spawnTriggers[i].ResetTrigger();
        }
    }

    // ---- The hit ----------------------------------------------------------------

    // Called by BossHitTarget when the player hits the boss. Returns true if the hit counted.
    public bool OnBossHit()
    {
        if (state != FightState.Fighting) return false; // intro, between rounds or already defeated: ignore

        BossLightRun lightRun = rounds[roundIndex].lightRun;
        if (lightRun != null && !lightRun.BossCanBeHit) return false; // the boss is still hidden in the dark

        state = FightState.Knockback;
        StartCoroutine(HitSequence());
        return true;
    }

    // The boss throws the player back, the path sinks, then the next round starts (or the boss is defeated).
    private IEnumerator HitSequence()
    {
        if (pathRoutine != null) StopCoroutine(pathRoutine);
        pathRoutine = null;
        StopLightRuns();

        BossRound round = rounds[roundIndex];
        bool lastRound = roundIndex >= rounds.Length - 1;

        if (onBossHit != null) onBossHit.Invoke();

        if (bossAnimator != null && !string.IsNullOrEmpty(hitTrigger)) bossAnimator.SetTrigger(hitTrigger); // it feels the hit

        if (lastRound)
        {
            if (hitReactSeconds > 0f) yield return new WaitForSeconds(hitReactSeconds);
            Defeat();
            yield break;
        }

        // The player is held still until the swing "connects", then the throw starts.
        if (player != null) player.enabled = false;         // no input while the boss swings
        if (playerBody != null) playerBody.enabled = false; // no falling while the boss swings

        if (hitReactSeconds > 0f) yield return new WaitForSeconds(hitReactSeconds);
        if (bossAnimator != null && !string.IsNullOrEmpty(throwTrigger)) bossAnimator.SetTrigger(throwTrigger); // now it swings back
        if (throwWindupSeconds > 0f) yield return new WaitForSeconds(throwWindupSeconds);

        if (playerBody != null) playerBody.enabled = true;  // ThrowPlayer below switches them off again for the flight
        if (player != null) player.enabled = true;

        // The path sinks back into the ground (the next round raises a new one).
        for (int i = 0; i < platforms.Count; i++)
        {
            platforms[i].Sink();
        }
        ClearEnemies();

        // Throw: the player flies in a big arc and lands on the next round's start point.
        BossRound nextRound = rounds[roundIndex + 1];
        if (player != null)
        {
            Transform landing = nextRound.playerStartPoint;
            if (landing == null) landing = round.playerStartPoint; // the next round has no start point: use this round's
            if (landing != null) yield return StartCoroutine(ThrowPlayer(landing.position, landing.rotation, round));
        }

        yield return new WaitForSeconds(knockbackSeconds);
        StartRound(roundIndex + 1, false); // the throw already put the player at the start
    }

    // Moves the player along a curved path ("arc") from where they are to 'target' in the round's flight time.
    // The player's controls and body are off during the flight, so nothing can stop the throw halfway
    // (no walls, no air braking). At the end the player is placed exactly on the target and gets control back.
    private IEnumerator ThrowPlayer(Vector3 target, Quaternion rotation, BossRound round)
    {
        player.PlayHit();                                   // the hit animation plays while flying
        player.enabled = false;                             // no input during the throw
        if (playerBody != null) playerBody.enabled = false; // a switched-off CharacterController lets us move the transform freely

        Vector3 start = player.transform.position;
        float peakHeight = Mathf.Max(start.y, target.y) + round.knockbackHeight; // the top of the arc
        float middleBase = (start.y + target.y) * 0.5f;                           // the straight line's height in the middle
        float flight = round.knockbackFlightSeconds;
        float elapsed = 0f;

        while (elapsed < flight)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flight); // 0 = start, 1 = landed

            // Sideways: straight from start to target. Up/down: the straight line plus a "hill"
            // that is 0 at both ends and reaches the peak in the middle (a parabola).
            Vector3 position = Vector3.Lerp(start, target, t);
            float hill = 4f * t * (1f - t);
            position.y += hill * (peakHeight - middleBase);

            player.transform.position = position;
            yield return null; // wait one frame
        }

        if (playerBody != null) playerBody.enabled = true;
        player.enabled = true;
        player.Teleport(target, rotation); // exact landing spot, speeds cleared, jumps refilled
    }

    // The boss sinks into the ground where it stands, moves under the new point, and rises up there.
    private IEnumerator MoveBossUnderground(Vector3 targetPosition, Quaternion targetRotation)
    {
        // 1. Sink down where it stands.
        Vector3 start = boss.position;
        Vector3 under = start + Vector3.down * bossSinkDepthMeters;
        yield return StartCoroutine(SlideBoss(start, under, bossSinkSeconds));

        // 2. Jump under the new point (nobody sees it, the boss is under the ground).
        Vector3 underTarget = targetPosition + Vector3.down * bossSinkDepthMeters;
        boss.SetPositionAndRotation(underTarget, targetRotation);
        if (bossWaitUnderSeconds > 0f) yield return new WaitForSeconds(bossWaitUnderSeconds);

        // 3. Rise up at the new point.
        yield return StartCoroutine(SlideBoss(underTarget, targetPosition, bossRiseSeconds));
    }

    // Moves the boss smoothly from 'from' to 'to' in 'seconds' (slow at the start and end).
    private IEnumerator SlideBoss(Vector3 from, Vector3 to, float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds)); // 0 -> 1, eased
            boss.position = Vector3.Lerp(from, to, t);
            yield return null; // wait one frame
        }
        boss.position = to;
    }

    // ---- Defeat ---------------------------------------------------------------

    // The last round was won: stop everything, clear the checkpoint, fire the event and load the next scene.
    private void Defeat()
    {
        state = FightState.Defeated;
        checkpointScene = ""; // a new visit to the boss level starts from the intro again
        checkpointRound = 0;
        checkpointAtTop = false;

        ClearEnemies();
        for (int i = 0; i < spawnTriggers.Length; i++) // the boss is beaten: no more enemies from the zones
        {
            if (spawnTriggers[i] != null) spawnTriggers[i].gameObject.SetActive(false);
        }
        if (bossAnimator != null && !string.IsNullOrEmpty(defeatTrigger)) bossAnimator.SetTrigger(defeatTrigger);
        if (Application.isEditor) Debug.Log(name + ": boss defeated!", this);
        if (onDefeated != null) onDefeated.Invoke();

        if (!string.IsNullOrEmpty(nextSceneName)) StartCoroutine(LoadNextScene());
    }

    // Waits a moment, then loads the scene after the boss.
    private IEnumerator LoadNextScene()
    {
        yield return new WaitForSecondsRealtime(nextSceneDelaySeconds); // "Realtime" still counts if the game is frozen
        GamePause.ResetAll();                                          // the next scene must not start frozen
        SceneManager.LoadScene(nextSceneName);
    }

    // OnDestroy runs when the scene closes. If the player did NOT die (they quit to the menu, pressed restart,
    // or went on to the next level), forget the checkpoint so the next visit starts with the intro.
    private void OnDestroy()
    {
        if (!playerDied)
        {
            checkpointScene = "";
            checkpointRound = 0;
            checkpointAtTop = false;
        }
    }

    // Scene view (select this object): yellow = player start points, red = boss points, one per round.
    private void OnDrawGizmosSelected()
    {
        if (rounds == null) return;

        for (int i = 0; i < rounds.Length; i++)
        {
            if (rounds[i] == null) continue;

            if (rounds[i].playerStartPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(rounds[i].playerStartPoint.position, 0.3f);
            }
            if (rounds[i].bossPoint != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(rounds[i].bossPoint.position, 0.5f);
            }
        }
    }
}
