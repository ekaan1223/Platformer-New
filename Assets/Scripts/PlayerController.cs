using UnityEngine;                // gives us access to Unity classes (MonoBehaviour, Vector3, Physics, Animator, etc.)
using UnityEngine.InputSystem;    // gives us access to the new Input System (InputAction, keyboard/gamepad bindings)

// PLAYER CONTROLLER
// Put this script on the Player object (the one with the CharacterController). The character model with the
// Animator is a CHILD of that object.
//
// This ONE script does the whole player:
//   1. reads the buttons (move, jump, sprint, dash, attack)
//   2. moves the CharacterController (walk, sprint, jump, double jump, dash, gravity)
//   3. turns the player
//   4. picks which animation plays
//
// Other scripts NEVER move the player or touch the Animator themselves. They call the public functions at the
// bottom of this file instead:
//   - PlayerSwordAttack -> TryConsumeAttackPress, BeginAttack, EndAttack, ClearAttackPress, IsGrounded
//   - PlayerStomp       -> Launch (the bounce), jumpHeight, VerticalVelocity, the Landed event (added automatically in Awake)
//   - JumpPad           -> Launch, TryConsumeJumpPress, JumpHeld, VerticalVelocity, HorizontalVelocity, gravity
//   - BossRoundFight    -> Teleport, Launch
//   - Ladder            -> StartClimbing, StopClimbing
//   - Damageable (Inspector events) -> PlayHit, Die
// So there is exactly ONE place that owns the speed and ONE place that decides the animation.
//
// WHAT HAPPENS EVERY FRAME (see Update):
//   read input -> dash -> jump -> sprint -> sideways speed -> up/down speed -> move -> ground check -> ledge lift -> turn -> animation
//
// ANIMATOR SETUP: the states and the arrows between them are made by hand in the Animator window.
// This script only sends these parameters; the arrows decide what plays. The names must match exactly:
//   Floats:   Speed, VerticalSpeed, MoveX, MoveY (walking direction compared to facing, for the Walk blend tree)
//   Bools:    Grounded, Sprinting, Dashing, Climbing, Dead
//   Triggers: Jump, DoubleJump, Attack, Hit
// A parameter the Animator Controller doesn't have is skipped, with one warning when the game starts.

[RequireComponent(typeof(CharacterController))] // Unity adds a CharacterController automatically if the object has none
public class PlayerController : MonoBehaviour   // MonoBehaviour = a script Unity can put on an object and call every frame
{
    // =====================================================================================
    // SETTINGS (shown in the Inspector)
    // IMPORTANT: these names must stay exactly the same, because Unity saves your Inspector values by name.
    // =====================================================================================

    [Header("References (empty = found automatically)")]
    public Transform cameraTransform;                       // movement is relative to this camera; empty = Camera.main (found in Awake)
    public Animator animator;                               // the Animator on the character model; empty = searched for in SetUpAnimator
    public RuntimeAnimatorController animatorController;    // if set, it is put on the Animator at start; empty = keep the Animator's own controller

    [Header("Input (empty bindings get default keys in AddDefaultBindings)")]
    public InputAction moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2"); // WASD / arrows / left stick, gives an (x, y) value
    public InputAction jumpAction = new InputAction("Jump", InputActionType.Button);     // space / A button
    public InputAction sprintAction = new InputAction("Sprint", InputActionType.Button); // left shift / left stick click
    public InputAction dashAction = new InputAction("Dash", InputActionType.Button);     // Q / B button
    public InputAction attackAction = new InputAction("Attack", InputActionType.Button); // left mouse / J / X button

    [Header("Walk & Sprint")]
    public float walkSpeed = 5f;            // top speed while walking (meters per second)
    public float sprintSpeed = 8f;          // top speed while the sprint button is held
    // SNAPPY vs SLIPPERY: these 4 values decide it. Time to reach full speed = speed / acceleration,
    // so walking at 5 m/s with 70 takes 5 / 70 = 0.07 seconds. Lower numbers = slower to start/stop = more slippery.
    public float groundAcceleration = 70f;  // how fast we speed up on the ground (m/s gained per second)
    public float groundDeceleration = 90f;  // how fast we slow down on the ground when no key is held (higher than acceleration = stops feel crisp)
    public float airAcceleration = 40f;     // how fast we speed up in the air (lower = less air control)
    public float airDeceleration = 25f;     // how fast we slow down in the air when no key is held (low = drift and keep momentum)

    [Header("Rotation")]
    public bool faceCameraDirection = true; // ON = while walking, face where the camera looks (S walks backwards). OFF = turn toward the walking direction
    public float turnSpeed = 720f;          // how fast the player turns at most (degrees per second)
    public float turnSmoothSeconds = 0.1f;  // softens turning: bigger = smoother, lazier turns. 0 = turn at a fixed speed (the old, sharp feel)
    public float bodyTurnAngle = 35f;       // camera-facing mode: walking diagonally (W+D, W+A, S+D, S+A) turns the model this many degrees toward the walking side. 0 = off

    [Header("Jump")]
    public float jumpHeight = 1f;           // how high a normal jump goes (meters)
    public int maxAirJumps = 1;             // how many extra jumps in the air (1 = double jump)
    public float airJumpHeight = 1f;        // how high the double jump goes (meters)
    public float jumpBufferSeconds = 0.15f; // a jump pressed this long BEFORE landing still counts
    public float coyoteSeconds = 0.12f;     // you can still jump this long AFTER walking off a ledge
    [Range(0f, 1f)]
    public float jumpReleaseMultiplier = 0.4f; // upward speed is multiplied by this when jump is let go early (short hop). 1 = always full height

    [Header("Ladder Jump (jump while climbing)")]
    public float ladderJumpHeight = 1f;     // how high the jump goes (meters)
    public float ladderJumpSpeed = 4f;      // a direction is held (A / D / S): how fast we fly that way (m/s). Same as the player's Walk Speed (4) = as far as a normal walking jump
    public float ladderHopSpeed = 1.5f;     // no direction held, or only W: a short hop away from the wall (m/s)
    public float ladderJumpSeconds = 0.2f;  // for this long after the jump we can't steer and can't grab a ladder again
    public float ladderLateJumpSeconds = 0.2f; // moving off the side of a ladder with A / D lets go of it: a jump this long after that still counts as a ladder jump

    [Header("Dash")]
    public float dashWindupSeconds = 0f;     // optional tiny crouch before the dash shoots off: the player hangs still for this long. 0 = instant (a pause reads as lag). Keep equal to PlayerMoveClipBuilder.DashWindupSeconds
    [Range(0f, 1f)]
    public float dashWindupSpeedFraction = 0.15f; // how much of the current speed is kept while winding up (0 = stop dead)
    public float dashSpeed = 10f;            // speed during the dash (m/s)
    public float dashSeconds = 0.15f;        // how long one dash lasts
    public float dashCooldownSeconds = 0.35f; // wait time after a dash before the next one
    public float dashBufferSeconds = 0.1f;   // a dash pressed this long too early (during cooldown) still happens
    public int maxAirDashes = 1;             // how many dashes allowed before touching the ground again
    [Range(0f, 1f)]
    public float dashExitSpeedFraction = 0.5f; // how much of the dash speed is kept when the dash ends

    [Header("Gravity")]
    public float gravity = 20f;              // how strongly we are pulled down (m/s per second). JumpPad reads this too, for its preview arc
    public float fallGravityMultiplier = 1.5f; // falling is this many times heavier than rising: snappier, less floaty
    public float maxFallSpeed = 10f;         // we never fall faster than this (m/s)
    public float groundStickSpeed = 1f;      // a small downward push while standing, so we stay glued to slopes

    [Header("Ground Check")]
    public LayerMask groundMask = ~0;        // which layers count as ground (~0 = all). Do NOT include the Player layer
    public float groundCheckDistance = 0.03f; // how far below the feet we still count as "on the ground" (meters)
    public float edgeSlideSpeed = 2f;        // when hanging on the very edge of something (touching it, but too far out to stand on it), push off it at this speed (m/s)

    [Header("Edge Help (smooth pushes around the edges of boxes)")]
    public float edgePushAcceleration = 15f; // how quickly the edge push builds up and fades away (m/s gained per second). Lower = softer, less noticeable
    [Range(0f, 1f)]
    public float ledgeLiftHeightFraction = 0.5f; // jumping into a box's side: if its top is lower than this part of the body (0.5 = the middle), the player is lifted onto it
    public float ledgeLiftExtraHeight = 0.02f;   // the feet stop exactly this far above the box's top, so they just clear the edge (meters)
    public float ledgeLiftSpeed = 3f;            // how fast the player rises up the side of the box (m/s). It slows down at the end, so it never goes higher than the top
    public float ledgeLiftForwardSpeed = 1.5f;   // while being lifted, the player moves toward the box at least this fast, so they land on top (m/s)

    [Header("Smooth Movement (untick a box to switch that fix off)")]
    public bool snapToGround = true;         // ON = small bumps, seams between colliders, rough mesh colliders and slopes keep the feet on the ground instead of hopping into the air for a moment
    public float groundSnapDistance = 0.1f;  // the biggest drop (meters) that is followed down while walking. Bigger drops are a real fall
    public bool slideAlongWalls = true;      // ON = after bumping a wall or the side of a box, the speed pushing INTO it is dropped, so the player glides along it instead of grinding against it

    [Header("Animation")]
    public float idleSpeedThreshold = 0.1f;  // below this speed (m/s) on the ground the Idle sound plays
    public float hitAnimationSeconds = 0.4f; // how long the Hit sound takes priority over the others after taking damage

    [Header("Sounds (one per animation, empty = silent)")]
    [Range(0f, 1f)]
    public float soundVolume = 1f;  // volume of every player sound
    // These LOOP for as long as their animation plays (use footsteps, wind, a climbing loop...):
    public AudioClip idleSound;     // plays while standing still
    public AudioClip walkSound;     // plays while walking
    public AudioClip runSound;      // plays while sprinting
    public AudioClip fallSound;     // plays while falling
    public AudioClip climbSound;    // plays while on a ladder
    // These play ONCE when their animation starts:
    public AudioClip jumpSound;     // the normal jump (and jump pads / stomp bounces)
    public AudioClip doubleJumpSound; // the jump in the air
    public AudioClip dashSound;     // the dash
    public AudioClip attackSound;   // each sword swing
    public AudioClip hitSound;      // taking damage
    public AudioClip deathSound;    // dying

    // =====================================================================================
    // STATE OTHER SCRIPTS CAN READ
    // [System.NonSerialized] = not shown in the Inspector and not saved: these are live values, rebuilt while playing.
    // Only THIS script should change them; other scripts just look at them.
    // =====================================================================================

    [System.NonSerialized] public bool IsGrounded;            // true while standing on the ground (set in UpdateGrounded). Read by PlayerSwordAttack
    [System.NonSerialized] public bool IsDashing;             // true during a dash (set in StartDash / EndDash)
    [System.NonSerialized] public bool IsSprinting;           // true while sprinting (set in UpdateSprint)
    [System.NonSerialized] public bool IsDead;                // true after Die() was called; stops all control
    [System.NonSerialized] public bool IsClimbing;            // true while holding on to a ladder (set in StartClimbing / StopClimbing)
    [System.NonSerialized] public bool JumpHeld;              // true while the jump button is held down (set in Update). Read by JumpPad
    [System.NonSerialized] public float VerticalVelocity;     // up/down speed in m/s (+ = up). Read by PlayerStomp and JumpPad
    [System.NonSerialized] public Vector3 HorizontalVelocity; // sideways speed (no up/down part). Read by JumpPad

    public event System.Action Landed; // a "shout" sent the frame we touch the ground again. PlayerStomp listens to it to end the stomp combo
    public event System.Action AirJumped; // a double jump just happened. PlayerMoveEffects listens to it (a puff under the feet)
    public event System.Action Launched;  // a jump pad or a stomp bounce just threw us up. PlayerMoveEffects listens to it

    // Dash "shouts", for effects (PlayerDashEffects: particles, camera shake, sound). DashDirection says which way.
    public event System.Action DashWindupStarted; // dash pressed: the short crouch begins
    public event System.Action DashLaunched;      // the crouch is over: the player shoots off
    public event System.Action DashEnded;         // the dash is over (ran out, or cancelled by a jump, ladder, launch, death...)
    public Vector3 DashDirection { get { return dashDirection; } } // the current / last dash direction (flat, length 1)
    public bool IsDashWindingUp { get { return IsDashing && dashWindupLeft > 0f; } } // true during the crouch before the dash moves

    // THE player of this scene (set in Awake, emptied in OnDestroy). Every other script finds the player through this,
    // instead of searching the whole scene (enemies, the boss, the camera, pickups, doors...). null = no player (yet / any more).
    public static PlayerController Current;

    // =====================================================================================
    // PRIVATE VARIABLES (only this script uses them)
    // =====================================================================================

    private CharacterController controller; // the Unity component that actually moves us and handles walls/floors (found in Awake)

    // Camera directions, worked out ONCE per frame in ReadMoveInput and reused by Rotate and BeginAttack
    private Vector3 cameraForward = Vector3.forward; // where the camera looks, flattened onto the ground (no up/down part)
    private Vector3 cameraRight = Vector3.right;     // the camera's right side, flattened onto the ground

    // Movement
    private Vector2 moveInput;                             // the raw keys / stick this frame (x = A/D, y = W/S), NOT turned by the camera. Used by Climb (set in ReadMoveInput)
    private Vector3 moveDirection;                         // where the player wants to walk, in world space, length 0..1 (set in ReadMoveInput)
    private bool hasMoveInput;                             // true if a move key / the stick is pressed this frame (set in ReadMoveInput)
    private float lastGroundedTime = float.NegativeInfinity; // the last time (Time.time) we were on the ground, for coyote time and the fall animation

    // Edges. Filled in by OnControllerColliderHit while controller.Move runs, then used by UpdateGrounded.
    private float normalStepOffset;       // the CharacterController's Step Offset from the Inspector (saved in Awake). It is switched OFF in the air so we don't snag on ledges
    private bool touchedBelow;            // did the last Move touch something under us? (set in MoveCharacter)
    private Vector3 floorNormal;          // the most upward-facing surface direction we touched below during the last Move (zero = none)
    private bool floorIsGround;           // is that surface on a groundMask layer?
    private bool hitCeiling;              // did the last Move hit something flat ABOVE us (a real ceiling, not just a corner)?
    private bool isOnEdge;                // true while hanging on an edge (touching something below but not standing on it)
    private Vector3 edgePushDirection;    // which way to slide on that edge: off it, or onto the box if most of us is over it (flat, length 1)
    private Vector3 edgePushVelocity;     // the edge push really used this frame. It eases toward the wanted push, so it never starts or stops with a jolt
    private bool touchedWall;             // did the last Move hit a wall (something standing up straight beside us)?
    private Vector3 wallNormal;           // the direction pointing out of that wall toward us (flat, length 1)
    private float lastLedgeLiftTime = float.NegativeInfinity; // when the last ledge lift ended, so one bump only gets one lift
    private bool isLedgeLifting;          // true while being lifted up the side of a box (set in TryLedgeLift, run by UpdateLedgeLift)
    private float ledgeLiftTargetFeetY;   // the height the feet are lifted to: the box's top + ledgeLiftExtraHeight
    private Vector3 ledgeLiftDirection;   // toward the box (flat, length 1)
    private float ledgeLiftStartTime;     // when the lift started, so a lift that can't finish gives up
    private float lastLaunchTime = float.NegativeInfinity; // when the last jump / jump pad / stomp bounce happened. Ground snapping waits a moment after it, so it never pulls a launch back down

    // Jump
    private bool groundJumpAvailable;  // true after touching the ground; used up by the first jump
    private int airJumpsUsed;          // how many double jumps were used since the last landing
    private bool jumpCutAvailable;     // true while a jump can still be made shorter by letting go of the button
    private bool lastJumpWasAirJump;   // true if the last jump was a double jump, so the DoubleJump animation plays

    // Ladder jump
    private Vector3 ladderJumpDirection = Vector3.back; // the flat direction away from the ladder, picked when we grab it (StartClimbing)
    private bool isLadderJumping;      // true while the jump carries us and steering is off (set in JumpOffLadder, ended in UpdateLadderJump)
    private bool isLadderHop;          // true if it is the short hop (no direction was held)
    private Vector2 ladderJumpInput;   // the move keys that were held when we jumped
    private float lastLadderSideExitTime = float.NegativeInfinity; // when we last moved off the side of a ladder (set in StopClimbing)
    private float lastLadderJumpTime = float.NegativeInfinity; // when the last leap happened

    // Dash
    private Vector3 dashDirection;     // the direction of the current dash (flat)
    private float dashTimeLeft;        // seconds left in the current dash
    private float dashWindupLeft;      // seconds left of the crouch before the dash moves (0 = moving)
    private float dashCooldownLeft;    // seconds left before another dash is allowed
    private int airDashesUsed;         // dashes used since the last landing

    // Input buffer: WHEN each button was last pressed. NegativeInfinity = "no press waiting".
    // Storing the time (not just true/false) lets a press made slightly too early still count a moment later.
    private float jumpPressedTime = float.NegativeInfinity;   // set in OnJumpPressed, used up in Jump / TryConsumeJumpPress
    private float dashPressedTime = float.NegativeInfinity;   // set in OnDashPressed, used up in StartDash
    private float attackPressedTime = float.NegativeInfinity; // set in OnAttackPressed, used up by PlayerSwordAttack through TryConsumeAttackPress

    // Things other scripts switched on
    private bool isAttacking;                 // true between BeginAttack and EndAttack (called by PlayerSwordAttack)
    private float attackSpeedMultiplier = 1f; // walking speed is multiplied by this while attacking
    private bool rotationLocked;              // true = don't turn (during a sword swing)
    private float hitTimeLeft;                // seconds left of the Hit animation (set in PlayHit)
    private Ladder currentLadder;             // the ladder we are holding on to (null = none). Set by StartClimbing, cleared by StopClimbing
    private Vector3 climbFacing = Vector3.forward; // the flat direction from us to the ladder, picked once when we grab it (only used if the ladder has Hold In Middle on)

    // Animator parameters. Unity finds them fastest by a number ("hash") instead of by name, so each name becomes a number once.
    // "static" = worked out once for every player, not once per object.
    private static int SpeedParameter = Animator.StringToHash("Speed");
    private static int VerticalSpeedParameter = Animator.StringToHash("VerticalSpeed");
    private static int GroundedParameter = Animator.StringToHash("Grounded");
    private static int SprintingParameter = Animator.StringToHash("Sprinting");
    private static int DashingParameter = Animator.StringToHash("Dashing");
    private static int ClimbingParameter = Animator.StringToHash("Climbing");
    private static int DeadParameter = Animator.StringToHash("Dead");
    private static int JumpParameter = Animator.StringToHash("Jump");
    private static int DoubleJumpParameter = Animator.StringToHash("DoubleJump");
    private static int AttackParameter = Animator.StringToHash("Attack");
    private static int HitParameter = Animator.StringToHash("Hit");
    private static int MoveXParameter = Animator.StringToHash("MoveX");
    private static int MoveYParameter = Animator.StringToHash("MoveY");
    private static string[] ParameterNames = // only used for the warning in FindAnimatorParameters
    {
        "Speed", "VerticalSpeed", "Grounded", "Sprinting", "Dashing", "Climbing", "Dead", "Jump", "DoubleJump", "Attack", "Hit", "MoveX", "MoveY"
    };
    private Vector2 moveBlend = Vector2.up; // walking direction compared to facing (x = A/D, y = W/S), smoothed. Sent as MoveX / MoveY
    private float bodyYawAmount;            // -1..1, how much of bodyTurnAngle the model is turned right now (smoothed)
    private Quaternion modelBaseRotation = Quaternion.identity; // the model's own local rotation at start; bodyTurnAngle is added on top of it
    private System.Collections.Generic.HashSet<int> animatorParameters = new System.Collections.Generic.HashSet<int>(); // the parameters the Animator Controller really has (filled in Start). A HashSet answers "is it in there?" in one step instead of walking the whole list, and that question is asked about 10 times every frame

    // Which move we are doing, used to pick its sound. Every name is turned into a number ONCE in Start.
    private int idleHash;
    private int walkHash;
    private int runHash;
    private int jumpHash;
    private int doubleJumpHash;
    private int fallHash;
    private int dashHash;
    private int attackHash;
    private int hitHash;
    private int deathHash;
    private int climbHash;
    private bool restartAnimation;    // true = play the move's sound again even if it is the same move (second swing, second jump)

    // Sound. Two speakers, so a one-time sound (jump) doesn't cut off the looping one (footsteps) and the other way around.
    private AudioSource loopSource;    // plays the looping sounds (walk, run...). Made in Awake
    private AudioSource oneShotSource; // plays the one-time sounds (jump, dash...). Made in Awake
    private int currentSound;          // the animation whose sound we played last, so each sound starts only once

    // =====================================================================================
    // UNITY FUNCTIONS (Unity calls these by itself)
    // =====================================================================================

    // Awake runs once, when the object is created, before any Update.
    private void Awake()
    {
        Current = this; // let every other script find the player (see Current above)

        controller = GetComponent<CharacterController>(); // find our CharacterController once and keep it (searching every frame would be slow)

        if (!controller.enabled) // a switched-off CharacterController can't move at all
        {
            Debug.LogWarning(name + ": the CharacterController was switched off, so the player could not move. Switching it on.", this);
            controller.enabled = true; // switch it back on
        }

        normalStepOffset = controller.stepOffset; // remember the step height set in the Inspector; UpdateGrounded switches it off in the air and back on when landing

        if (cameraTransform == null && Camera.main != null) // no camera dragged in, but the scene has a Main Camera
        {
            cameraTransform = Camera.main.transform; // use it (Camera.main is a search, so we do it only once, here)
        }

        if (GetComponent<PlayerStomp>() == null) gameObject.AddComponent<PlayerStomp>(); // stomping lives in its own script (PlayerStomp); add it if the player doesn't have it yet

        loopSource = gameObject.AddComponent<AudioSource>();    // the speaker for looping sounds
        loopSource.loop = true;                                 // walking sounds repeat until the animation changes
        loopSource.playOnAwake = false;                         // silent until UpdateSound starts it
        loopSource.volume = soundVolume;                        // the volume from the Inspector
        oneShotSource = gameObject.AddComponent<AudioSource>(); // the speaker for one-time sounds
        oneShotSource.playOnAwake = false;                      // silent until UpdateSound uses it
        oneShotSource.volume = soundVolume;                     // the volume from the Inspector

        SetUpAnimator();      // find the Animator and prepare it (see the Helpers section)
        AddDefaultBindings(); // give every button default keys if none were set in the Inspector

        // Tell the Input System: "when this button is pressed, call this function". The functions only remember the time.
        jumpAction.performed += OnJumpPressed;
        dashAction.performed += OnDashPressed;
        attackAction.performed += OnAttackPressed;
    }

    // Start runs once, after every Awake, right before the first Update.
    private void Start()
    {
        FindAnimatorParameters(); // learn which parameters the Animator Controller has, and warn about missing ones

        // Turn every move's name into its number.
        idleHash = GetStateHash("Idle");
        walkHash = GetStateHash("Walk");
        runHash = GetStateHash("Run");
        jumpHash = GetStateHash("Jump");
        doubleJumpHash = GetStateHash("DoubleJump");
        fallHash = GetStateHash("Fall");
        dashHash = GetStateHash("Dash");
        attackHash = GetStateHash("Attack");
        hitHash = GetStateHash("Hit");
        deathHash = GetStateHash("Death");
        climbHash = GetStateHash("Climb");
    }

    // OnDestroy runs when the player object goes away (the level unloads).
    private void OnDestroy()
    {
        if (Current == this) Current = null; // the next level's player takes over
    }

    // True if this collider belongs to the player (its body, or any child of it, like the sword).
    // Trigger zones (ladders, pickups, doors, jump pads...) use it to ask "is it the player who walked in?".
    // It only climbs the hierarchy to the player, so it is cheaper than searching the parents for a component.
    public static bool IsPlayer(Collider other)
    {
        if (Current == null || other == null) return false;    // no player in the scene, or nothing touched
        return other.transform.IsChildOf(Current.transform);  // IsChildOf is also true for the player object itself
    }

    // OnEnable runs when the script is switched on. Input actions only listen to keys while enabled.
    private void OnEnable()
    {
        moveAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
        dashAction.Enable();
        attackAction.Enable();
    }

    // OnDisable runs when the script is switched off (or the object is destroyed): stop listening to keys.
    private void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
        sprintAction.Disable();
        dashAction.Disable();
        attackAction.Disable();
    }

    // Update runs once every frame. The ORDER matters: each step uses what the step before it decided.
    private void Update()
    {
        float deltaTime = Time.deltaTime; // seconds since the last frame; multiplying by it makes speeds the same at any frame rate

        JumpHeld = jumpAction.IsPressed();       // remember if jump is held, for the short-hop check and for JumpPad
        ReadMoveInput();                         // 1. which way do we want to walk? (also saves the camera directions)
        if (hitTimeLeft > 0f) hitTimeLeft -= deltaTime; // count down the Hit animation timer

        if (IsClimbing) // on a ladder: climbing replaces steps 2-9 below
        {
            Climb(deltaTime);  // move up/down the ladder
            UpdateAnimation(); // still pick the animation (Climb)
            return;            // skip normal walking, jumping and gravity this frame
        }

        if (!IsDead) // a dead player can't start dashes or jumps
        {
            UpdateDash(deltaTime); // 2. start / continue / end a dash
            UpdateJump();          // 3. start a jump, or cut it short
        }

        UpdateSprint();                // 4. are we sprinting? (needs IsGrounded from last frame and isAttacking)
        ApplyHorizontal(deltaTime);    // 5. change the sideways speed toward the wanted speed
        ApplyVertical(deltaTime);      // 6. apply gravity to the up/down speed
        UpdateLedgeLift(deltaTime);    // 6b. being lifted onto a box? that replaces the speeds from steps 5 and 6
        MoveCharacter(deltaTime);      // 7. actually move, using the speeds from steps 5 and 6
        UpdateGrounded();              // 8. after moving: are we on the ground now?
        TryLedgeLift();                // 8b. jumped into the side of a low box? lift onto it (needs the wall found during the move)
        Rotate(deltaTime);             // 9. turn the player
        UpdateAnimation();             // 10. pick the animation from everything above
    }

    // =====================================================================================
    // INPUT CALLBACKS (the Input System calls these the moment a button is pressed; hooked up in Awake)
    // =====================================================================================

    private void OnJumpPressed(InputAction.CallbackContext context)
    {
        jumpPressedTime = Time.time; // remember WHEN; UpdateJump checks if this press is still recent enough
    }

    private void OnDashPressed(InputAction.CallbackContext context)
    {
        dashPressedTime = Time.time; // remember WHEN; UpdateDash checks if this press is still recent enough
    }

    private void OnAttackPressed(InputAction.CallbackContext context)
    {
        attackPressedTime = Time.time; // remember WHEN; PlayerSwordAttack asks for it through TryConsumeAttackPress
    }

    // =====================================================================================
    // MOVEMENT
    // =====================================================================================

    // Turns the keys / stick into a direction in the world, relative to the camera.
    private void ReadMoveInput()
    {
        Vector2 input = Vector2.zero;                   // (x = left/right, y = forward/back), zero if dead
        if (!IsDead) input = moveAction.ReadValue<Vector2>(); // read the keys / stick
        moveInput = input;                              // keep the raw keys too, for climbing (W/S = up/down, A/D = sideways)

        if (cameraTransform != null) // with a camera: "forward" means "where the camera looks"
        {
            cameraForward = Flatten(cameraTransform.forward); // flattened so looking down doesn't make us walk into the floor
            cameraRight = Flatten(cameraTransform.right);
        }

        moveDirection = cameraForward * input.y + cameraRight * input.x; // mix forward and right by how much each key is pressed
        moveDirection = Vector3.ClampMagnitude(moveDirection, 1f);      // diagonals would be longer than 1 (faster): cut them back to 1
        hasMoveInput = moveDirection.sqrMagnitude > 0.0001f;            // sqrMagnitude = length squared; skips a square root, which is cheaper
    }

    // Decides if we sprint. Only decided on the ground, so a sprinting jump keeps its sprint speed in the air.
    private void UpdateSprint()
    {
        if (!IsGrounded) return; // in the air: keep whatever we had when we left the ground

        IsSprinting = sprintAction.IsPressed() && hasMoveInput && !isAttacking && !IsDashing && !IsDead; // sprint only if ALL of these are true
    }

    // Moves the sideways speed a little toward the speed we want. This gives smooth speeding up and slowing down.
    private void ApplyHorizontal(float deltaTime)
    {
        UpdateLadderJump();          // is the leap off a ladder over?
        if (isLadderJumping) return; // not yet: keep the speed of the jump

        if (IsDashing) // during a dash the speed is fixed
        {
            if (dashWindupLeft > 0f) return;                // winding up: keep the slowed-down speed set in StartDash
            HorizontalVelocity = dashDirection * dashSpeed; // full dash speed in the dash direction
            return;                                         // skip the normal walking code below
        }

        float topSpeed = walkSpeed;                   // normally walk speed...
        if (IsSprinting) topSpeed = sprintSpeed;      // ...or sprint speed
        if (isAttacking) topSpeed *= attackSpeedMultiplier; // slower while swinging the sword (set by BeginAttack)

        Vector3 targetVelocity = moveDirection * topSpeed; // the speed we WANT (zero when no key is held)

        float rate;                                   // how fast we may change speed this frame
        if (IsGrounded)
        {
            if (hasMoveInput) rate = groundAcceleration; // on ground, key held: speed up
            else rate = groundDeceleration;              // on ground, no key: brake
        }
        else
        {
            if (hasMoveInput) rate = airAcceleration;    // in air, key held: steer a bit
            else rate = airDeceleration;                 // in air, no key: drift (keep most momentum)
        }

        HorizontalVelocity = Vector3.MoveTowards(HorizontalVelocity, targetVelocity, rate * deltaTime); // step toward the wanted speed, never overshooting
    }

    // Applies gravity to the up/down speed.
    private void ApplyVertical(float deltaTime)
    {
        if (IsDashing) // dashes fly in a straight line
        {
            VerticalVelocity = 0f; // no falling during a dash
            return;
        }

        if (IsGrounded && VerticalVelocity <= 0f) // standing on the ground and not jumping
        {
            VerticalVelocity = -groundStickSpeed; // a small push down keeps us glued to slopes and steps
            return;
        }

        float appliedGravity = gravity;                                  // normal gravity while rising...
        if (VerticalVelocity < 0f) appliedGravity *= fallGravityMultiplier; // ...heavier while falling

        VerticalVelocity -= appliedGravity * deltaTime;                  // gravity pulls the speed down a bit every frame
        if (VerticalVelocity < -maxFallSpeed) VerticalVelocity = -maxFallSpeed; // but never faster than the max fall speed
    }

    // Moves the CharacterController. It slides along walls and stops at floors by itself.
    private void MoveCharacter(float deltaTime)
    {
        Vector3 velocity = HorizontalVelocity;   // start with the sideways speed (from ApplyHorizontal)
        velocity.y = VerticalVelocity;           // add the up/down speed (from ApplyVertical)

        // Hanging on an edge (found by UpdateGrounded last frame): slide off it, or onto the box. The push eases in and out
        // (MoveTowards) instead of switching on at full speed, so it feels like a gentle slide, not a shove.
        Vector3 wantedEdgePush = Vector3.zero;                                // no edge: the push fades away
        if (isOnEdge) wantedEdgePush = edgePushDirection * edgeSlideSpeed;    // on an edge: the push we want
        edgePushVelocity = Vector3.MoveTowards(edgePushVelocity, wantedEdgePush, edgePushAcceleration * deltaTime);
        velocity += edgePushVelocity;

        floorNormal = Vector3.zero; // forget last frame's contacts; OnControllerColliderHit fills these in again during Move
        floorIsGround = false;
        hitCeiling = false;
        touchedWall = false;

        CollisionFlags flags = controller.Move(velocity * deltaTime); // speed x time = distance to move this frame. Returns what we bumped into
        // NOTE: while Move runs, Unity calls OnControllerColliderHit (below, and in PlayerStomp) for everything we touch.

        touchedBelow = (flags & CollisionFlags.Below) != 0; // something is under us (real ground OR just an edge); UpdateGrounded decides which

        // Bumped into a wall: forget the part of our speed that pushes INTO it (keep the part along it).
        // Otherwise we keep "pressing" on the wall, grind on the seams between boxes, and shoot off at full speed when the wall ends.
        if (slideAlongWalls && touchedWall && !IsDashing && !isLedgeLifting)
        {
            float speedIntoWall = Vector3.Dot(HorizontalVelocity, wallNormal); // negative = moving toward the wall
            if (speedIntoWall < 0f) HorizontalVelocity -= wallNormal * speedIntoWall;
        }

        if (hitCeiling && VerticalVelocity > 0f) VerticalVelocity = 0f; // bonked our head on a real ceiling: stop going up so we fall right away
        if (hitCeiling) isLedgeLifting = false;                          // ...and a ledge lift can't go on through it either
        // (Only a FLAT ceiling counts. Brushing a corner with our head used to kill the whole jump; now we just slide past it.)
    }

    // Unity calls this for EVERY surface the CharacterController touches during controller.Move (in MoveCharacter).
    // hit.normal = the direction pointing out of the surface toward us. Up = floor, down = ceiling, sideways = wall,
    // tilted = a slope or the EDGE of a box (edges give a tilted direction, pointing away from the edge).
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y < -0.7f) hitCeiling = true; // pointing mostly down = a flat ceiling above us (MoveCharacter uses this)

        if (Mathf.Abs(hit.normal.y) < 0.3f) // pointing mostly sideways = a wall beside us (TryLedgeLift uses this)
        {
            Vector3 flat = hit.normal;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f)
            {
                wallNormal = flat.normalized;
                touchedWall = true;
            }
        }

        if (hit.normal.y > floorNormal.y) // pointing more upward than anything else we touched this Move = our best "floor"
        {
            floorNormal = hit.normal;                                              // remember its direction (UpdateGrounded checks how steep it is)
            floorIsGround = (groundMask.value & (1 << hit.gameObject.layer)) != 0; // is its layer ticked in groundMask? (1 << layer = that layer's bit)
        }
    }

    // Checks if we are standing on the ground, and resets jumps / dashes when we are.
    private void UpdateGrounded()
    {
        bool wasGrounded = IsGrounded; // remember last frame's answer, to find the exact frame we land

        // Standing on what we touched: something under us, on a ground layer, and flat enough (not steeper than the slope limit).
        bool standingOnContact = touchedBelow && floorIsGround && Vector3.Angle(floorNormal, Vector3.up) <= controller.slopeLimit;

        // While moving upward we are never grounded (otherwise we could jump again right after jumping).
        // || stops early: if the contact already says "ground", the extra ground probe (CastGround) is skipped. && does the same for the first part.
        IsGrounded = VerticalVelocity <= 0.01f && (standingOnContact || CastGround(0f));

        // We were on the ground last frame and now there's a tiny gap under us (a bump, a seam, a downhill slope)?
        // Pull the feet back down onto the ground instead of hopping into the air for a frame.
        if (!IsGrounded && wasGrounded && TrySnapToGround()) IsGrounded = true;

        // EDGE CHECK: we touch something below, but it doesn't count as ground -> we're hanging on a corner.
        // The CharacterController won't slide off by itself, so without this the player would get stuck there.
        isOnEdge = false;                                // assume not, until proven below
        if (touchedBelow && !IsGrounded && VerticalVelocity <= 0f)
        {
            if (VerticalVelocity < -groundStickSpeed) VerticalVelocity = -groundStickSpeed; // something holds us up, so don't build up fall speed while hanging

            edgePushDirection = floorNormal; // the edge's direction points away from the edge and up...
            edgePushDirection.y = 0f;        // ...keep only the sideways part = "away from the edge"
            if (edgePushDirection.sqrMagnitude > 0.0001f) // a perfectly flat surface has no sideways part: nothing to slide off
            {
                edgePushDirection.Normalize(); // length 1, so edgeSlideSpeed is the real speed
                if (CenterIsOverGround()) edgePushDirection = -edgePushDirection; // more than half of us is on top: push onto the box instead of off it
                isOnEdge = true;               // MoveCharacter adds the push next frame
            }
        }

        // Step Offset lets the CharacterController walk up small steps. In the air it makes us catch on ledges we
        // jump past, so it is only on while grounded. (Only changed when needed.)
        float wantedStepOffset = 0f;                          // in the air: off
        if (IsGrounded) wantedStepOffset = normalStepOffset;  // on the ground: the Inspector value
        if (controller.stepOffset != wantedStepOffset) controller.stepOffset = wantedStepOffset;

        if (IsGrounded) // on the ground: refill everything
        {
            lastGroundedTime = Time.time;       // for coyote time and the fall animation delay
            groundJumpAvailable = true;         // the normal jump is available again
            airJumpsUsed = 0;                   // double jumps are refilled
            if (!IsDashing) airDashesUsed = 0;  // air dashes are refilled (not during a dash along the ground)
        }

        if (IsGrounded && !wasGrounded) // this is the frame we touched down
        {
            ResetAnimatorTrigger(JumpParameter);       // a jump trigger no arrow used must not fire later, while walking
            ResetAnimatorTrigger(DoubleJumpParameter);
            if (Landed != null) Landed(); // tell everyone listening (PlayerStomp ends its combo)
        }
    }

    // Turns the player smoothly toward where it should face.
    private void Rotate(float deltaTime)
    {
        if (rotationLocked || IsDead) return; // no turning during a locked sword swing or when dead

        Vector3 lookDirection;                                               // where we want to face
        if (IsDashing) lookDirection = dashDirection;                        // face the dash
        else if (faceCameraDirection && cameraTransform != null && hasMoveInput) lookDirection = cameraForward; // face where the camera looks (worked out in ReadMoveInput). Only while walking, so standing still you can orbit the camera freely around the player
        else lookDirection = moveDirection;                                  // face where we walk

        if (lookDirection.sqrMagnitude < 0.0001f) return; // no direction (standing still): keep the current rotation

        Quaternion target = Quaternion.LookRotation(lookDirection.normalized, Vector3.up); // the rotation that faces lookDirection

        // Soft turn: each frame cover a part of the remaining angle (fast at first, gently easing in at the end),
        // instead of turning at one fixed speed and stopping dead. turnSmoothSeconds = 0 switches this off.
        Quaternion wanted = target;
        if (turnSmoothSeconds > 0f && !IsDashing)
        {
            float ease = 1f - Mathf.Exp(-deltaTime / turnSmoothSeconds); // same feel at any frame rate
            wanted = Quaternion.Slerp(transform.rotation, target, ease);
        }
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * deltaTime); // but never faster than turnSpeed degrees per second
    }

    // =====================================================================================
    // JUMP
    // =====================================================================================

    private void UpdateJump()
    {
        // Holding A / D moves us off the side of a ladder. A jump pressed just after that is still a ladder jump.
        bool justLeftLadder = !IsGrounded && Time.time - lastLadderSideExitTime <= ladderLateJumpSeconds;
        if (justLeftLadder && IsPressRecent(jumpPressedTime, jumpBufferSeconds))
        {
            JumpOffLadder();
            return;
        }

        if (IsPressRecent(jumpPressedTime, jumpBufferSeconds)) // jump was pressed recently and not used yet
        {
            bool withinCoyoteTime = Time.time - lastGroundedTime <= coyoteSeconds; // left the ground only a moment ago?

            if (groundJumpAvailable && (IsGrounded || withinCoyoteTime)) // normal jump: on the ground, or just walked off a ledge
            {
                groundJumpAvailable = false;     // used up until we land again (UpdateGrounded refills it)
                Jump(jumpHeight, false);         // false = not a double jump
            }
            else if (airJumpsUsed < maxAirJumps && !WillLandBeforeBufferEnds()) // double jump, unless we're about to land anyway
            {
                airJumpsUsed++;                  // count it (UpdateGrounded resets it)
                Jump(airJumpHeight, true);       // true = double jump (plays the DoubleJump animation)
            }
        }

        // Variable jump height: letting go of jump while still going up makes the jump shorter.
        if (!jumpCutAvailable) return;  // no jump to cut (or already cut)

        if (VerticalVelocity <= 0f)     // already at the top / falling
        {
            jumpCutAvailable = false;   // too late to cut now
        }
        else if (!JumpHeld)             // still going up but the button was let go
        {
            VerticalVelocity *= jumpReleaseMultiplier; // cut the upward speed -> short hop
            jumpCutAvailable = false;   // only cut once per jump
        }
    }

    // Does the jump itself. Called by UpdateJump.
    private void Jump(float height, bool airJump)
    {
        if (IsDashing) EndDash(); // jumping cancels a dash
        isLedgeLifting = false;   // ...and a ledge lift (the jump takes over)

        VerticalVelocity = JumpSpeed(height);   // the upward speed needed to reach that height
        lastLaunchTime = Time.time;             // ground snapping must leave this jump alone
        jumpPressedTime = float.NegativeInfinity; // the press is used up, so it can't jump twice
        jumpCutAvailable = true;                // letting go of the button may now shorten this jump
        lastJumpWasAirJump = airJump;           // so ChooseAnimation picks Jump or DoubleJump
        restartAnimation = true;                // play the jump sound again, even if it was already playing
        if (airJump) SetAnimatorTrigger(DoubleJumpParameter); // the DoubleJump arrow fires...
        else SetAnimatorTrigger(JumpParameter);               // ...or the Jump arrow
        if (airJump && AirJumped != null) AirJumped();        // tell the effects about the double jump
    }

    // If we will touch the ground before the jump press expires, keep the press for a real ground jump
    // instead of wasting the double jump a few centimeters above the floor.
    private bool WillLandBeforeBufferEnds()
    {
        if (VerticalVelocity >= 0f) return false; // going up: we won't land soon

        float bufferTimeLeft = jumpBufferSeconds - (Time.time - jumpPressedTime); // how long the press stays valid
        float fallDistance = -VerticalVelocity * bufferTimeLeft;                    // roughly how far we fall in that time
        return CastGround(fallDistance);                                            // is there ground within that distance?
    }

    // =====================================================================================
    // LADDER
    // =====================================================================================

    // Moves us up and down the ladder. Called by Update instead of the normal movement while IsClimbing.
    private void Climb(float deltaTime)
    {
        if (IsPressRecent(jumpPressedTime, jumpBufferSeconds)) // jump pressed: leap off instead of climbing on
        {
            JumpOffLadder();
            return;
        }

        if (currentLadder.holdInMiddle) TurnToLadder(deltaTime); // look at the ladder instead of hanging beside it

        HorizontalVelocity = cameraRight * moveInput.x * currentLadder.climbSpeed; // A = left, D = right (as the camera sees it). Leaving the ladder's box sideways lets go (Ladder.OnTriggerExit), so we fall
        VerticalVelocity = moveInput.y * currentLadder.climbSpeed; // W = up (+), S = down (-), nothing = hang still (0)
        Vector3 velocity = HorizontalVelocity + Vector3.up * VerticalVelocity; // sideways and up/down together
        if (currentLadder.holdInMiddle && Mathf.Abs(moveInput.x) < 0.1f) velocity += PullToLadder(deltaTime); // no A / D: slide to the middle of the ladder
        CollisionFlags flags = controller.Move(velocity * deltaTime); // speed x time = distance; returns what we bumped into

        bool reachedFloor = (flags & CollisionFlags.Below) != 0;      // our feet touched the floor while climbing down
        if (reachedFloor && VerticalVelocity < 0f) StopClimbing(currentLadder); // at the bottom: let go, so we can walk away
    }

    // Jumps off the ladder toward the held direction. Called by Climb, and by UpdateJump right after we moved off its side.
    private void JumpOffLadder()
    {
        // The ladder hangs on a wall and "away" points into it? Then the free side is the other one.
        if (IsWallClose(ladderJumpDirection) && !IsWallClose(-ladderJumpDirection)) ladderJumpDirection = -ladderJumpDirection;

        StopClimbing(currentLadder);        // let go first
        lastLadderSideExitTime = float.NegativeInfinity; // this jump uses up the late jump
        IsGrounded = false;                 // climbing doesn't update this, so it could still be true from before the ladder
        IsSprinting = false;                // same: a sprint from before the ladder would change the distance
        groundJumpAvailable = false;        // this is the normal jump...
        airJumpsUsed = 0;                   // ...and the double jump is available after it
        Jump(ladderJumpHeight, false);
        jumpCutAvailable = false;           // a short tap jumps just as far as a long press

        // The held direction, without the part that pushes into the wall (W while looking at the wall).
        Vector3 direction = moveDirection;
        float awayPart = Vector3.Dot(direction, ladderJumpDirection);
        if (awayPart < 0f) direction -= ladderJumpDirection * awayPart;

        isLadderHop = direction.magnitude < 0.5f; // almost nothing left: no direction, or only W
        if (isLadderHop) HorizontalVelocity = ladderJumpDirection * ladderHopSpeed;
        else HorizontalVelocity = direction.normalized * ladderJumpSpeed;

        isLadderJumping = true;
        ladderJumpInput = moveInput;
        lastLadderJumpTime = Time.time;
    }

    // True if something solid is right beside the middle of our body in this direction. Called by JumpOffLadder.
    private bool IsWallClose(Vector3 direction)
    {
        Vector3 center = transform.TransformPoint(controller.center);
        float distance = controller.radius * transform.lossyScale.y + 0.3f; // from our middle to a bit past our side
        return Physics.Raycast(center, direction, distance, groundMask, QueryTriggerInteraction.Ignore);
    }

    // Decides when we can steer again after a ladder jump. Called by ApplyHorizontal.
    // Most players still hold W (climb up) when they hop off, and that would fly them straight back to the ladder.
    // So after a hop, the held W does nothing until the keys change, or until we land.
    private void UpdateLadderJump()
    {
        if (!isLadderJumping) return;

        bool justJumped = Time.time - lastLadderJumpTime < ladderJumpSeconds;
        bool sameKeysHeld = hasMoveInput && (moveInput - ladderJumpInput).sqrMagnitude < 0.1f;
        if (IsGrounded || IsDashing || IsDead) isLadderJumping = false; // landed, dashed or died
        else if (!justJumped && !(isLadderHop && sameKeysHeld)) isLadderJumping = false; // normal steering again
    }

    // Picks which side of the ladder we are on, so we can face it. Called once, by StartClimbing.
    // Only the four sides count (never a corner), so the player always hangs flat against one side.
    private void PickClimbSide(Ladder ladder)
    {
        Vector3 toLadder = ladder.transform.position - transform.position; // from us to the middle of the ladder
        Vector3 forward = Flatten(ladder.transform.forward);
        Vector3 right = Flatten(ladder.transform.right);
        float alongForward = Vector3.Dot(toLadder, forward);
        float alongRight = Vector3.Dot(toLadder, right);

        if (Mathf.Abs(alongForward) >= Mathf.Abs(alongRight)) climbFacing = forward * Mathf.Sign(alongForward);
        else climbFacing = right * Mathf.Sign(alongRight);
    }

    // Turns the player toward the ladder. Called by Climb.
    private void TurnToLadder(float deltaTime)
    {
        Quaternion target = Quaternion.LookRotation(climbFacing, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * deltaTime);
    }

    // The speed that slides us in front of the middle of the ladder and keeps us against it. Called by Climb.
    private Vector3 PullToLadder(float deltaTime)
    {
        Vector3 toLadder = currentLadder.transform.position - transform.position;
        toLadder.y = 0f;
        Vector3 sideways = toLadder - climbFacing * Vector3.Dot(toLadder, climbFacing); // only the part along the ladder's side

        // Never faster than climbSpeed, and slower at the end so we stop exactly in the middle.
        Vector3 pull = Vector3.zero;
        if (deltaTime > 0f) pull = Vector3.ClampMagnitude(sideways / deltaTime, currentLadder.climbSpeed);
        return pull + climbFacing * (currentLadder.climbSpeed * 0.5f); // the ladder itself is solid, so this only holds us against it
    }

    // =====================================================================================
    // DASH
    // =====================================================================================

    private void UpdateDash(float deltaTime)
    {
        if (IsDashing) // a dash is running
        {
            if (dashWindupLeft > 0f)             // still crouching before the burst
            {
                dashWindupLeft -= deltaTime;
                if (dashWindupLeft <= 0f) LaunchDash(); // crouch over: shoot off
                return;
            }
            dashTimeLeft -= deltaTime;           // count it down
            if (dashTimeLeft <= 0f) EndDash();   // time is up
            return;                              // can't start a new dash during one
        }

        if (dashCooldownLeft > 0f) dashCooldownLeft -= deltaTime; // count down the cooldown

        if (!IsPressRecent(dashPressedTime, dashBufferSeconds)) return; // dash wasn't pressed recently
        if (dashCooldownLeft > 0f) return;                              // still cooling down (the press stays buffered for a moment)
        if (!IsGrounded && airDashesUsed >= maxAirDashes) return;       // no air dashes left

        StartDash();
    }

    private void StartDash()
    {
        if (hasMoveInput) dashDirection = moveDirection.normalized; // dash where the stick points...
        else dashDirection = transform.forward;                     // ...or forward if nothing is pressed
        dashDirection.y = 0f;                                       // keep it flat

        if (!IsGrounded) airDashesUsed++; // count air dashes (UpdateGrounded resets the count)
        isLedgeLifting = false;           // a dash cancels a ledge lift

        IsDashing = true;                          // ApplyHorizontal / ApplyVertical / Rotate / ChooseAnimation all check this
        dashTimeLeft = dashSeconds;                // how long it lasts (counted down in UpdateDash, after the wind-up)
        dashWindupLeft = dashWindupSeconds;        // the short crouch first (counted down in UpdateDash)
        dashPressedTime = float.NegativeInfinity;  // the press is used up
        VerticalVelocity = 0f;                     // stop falling / rising: the player hangs in the air during the crouch
        HorizontalVelocity *= dashWindupSpeedFraction; // brake hard into the crouch, so the burst after it stands out
        jumpCutAvailable = false;                  // the dash replaced the jump, nothing to cut
        restartAnimation = true;                   // play the dash sound again
        if (DashWindupStarted != null) DashWindupStarted();
        if (dashWindupLeft <= 0f) LaunchDash();    // no wind-up set: go right away
    }

    // The crouch is over: the dash starts moving (ApplyHorizontal now uses the full dash speed).
    private void LaunchDash()
    {
        dashWindupLeft = 0f;
        if (DashLaunched != null) DashLaunched();
    }

    private void EndDash()
    {
        IsDashing = false;                       // back to normal movement
        dashWindupLeft = 0f;                     // a dash cancelled during its crouch is over too
        dashCooldownLeft = dashCooldownSeconds;  // start the cooldown
        HorizontalVelocity = Vector3.ClampMagnitude(HorizontalVelocity, dashSpeed * dashExitSpeedFraction); // keep only part of the dash speed
        if (DashEnded != null) DashEnded();
    }

    // =====================================================================================
    // ANIMATION (the ONE place that tells the Animator what the player is doing; the arrows decide what plays)
    // =====================================================================================

    private void UpdateAnimation()
    {
        UpdateSound(ChooseAnimation()); // play the sound of the current move
        restartAnimation = false;       // the restart request is handled, so it doesn't repeat every frame

        if (animator == null || animator.runtimeAnimatorController == null) return; // nothing to animate

        // A conversation froze the game while we stand on the ground: play Idle instead of freezing in the last pose.
        // On a ladder or in the air the pose stays frozen, because standing there would look wrong.
        bool idleInDialogue = GamePause.IsDialogueFreezing && !GamePause.IsMenuOpen && IsGrounded && !IsClimbing && !IsDead;

        // UnscaledTime = the Animator keeps playing while the game is frozen. Normal = it follows the game speed.
        AnimatorUpdateMode wantedMode = AnimatorUpdateMode.Normal;
        if (idleInDialogue) wantedMode = AnimatorUpdateMode.UnscaledTime;
        if (animator.updateMode != wantedMode) animator.updateMode = wantedMode;

        // For Idle the Animator is told that we stand still. The real speed is kept, so we carry on normally afterwards.
        float shownSpeed = HorizontalVelocity.magnitude;
        if (idleInDialogue) shownSpeed = 0f;

        SetAnimatorFloat(SpeedParameter, shownSpeed);
        SetAnimatorFloat(VerticalSpeedParameter, VerticalVelocity);
        SetAnimatorBool(GroundedParameter, IsGrounded);
        SetAnimatorBool(SprintingParameter, IsSprinting && !idleInDialogue);
        SetAnimatorBool(DashingParameter, IsDashing && !idleInDialogue);
        SetAnimatorBool(ClimbingParameter, IsClimbing);
        SetAnimatorBool(DeadParameter, IsDead);

        // On a ladder the Climb animation only plays while we move on it. Hanging still = the animation stands still too.
        // Only the Climb animation itself is stopped: while the Animator blends to or from it, time keeps running.
        bool hangingStill = IsClimbing && !IsDead && moveInput.sqrMagnitude < 0.01f;
        bool playingClimb = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == climbHash && !animator.IsInTransition(0);
        if (hangingStill && playingClimb) animator.speed = 0f;
        else animator.speed = 1f;

        // MoveX / MoveY: which way we walk compared to where we face, for the Walk blend tree:
        // W = forward, S = walking backwards, A / D = strafe, W+A / W+D = turning walk.
        // In the other rotation mode the player always faces where it walks, so it is always "forward".
        bool canTurnBody = !IsDead && !IsDashing && !IsClimbing && !rotationLocked && IsGrounded && hasMoveInput;
        if (hasMoveInput) // standing still keeps the last direction, so stopping doesn't flash a different walk
        {
            Vector2 targetMove = Vector2.up;                                       // the other rotation mode: always "forward"
            if (faceCameraDirection) targetMove = Vector2.ClampMagnitude(moveInput, 1f); // camera-facing mode: the keys as they are
            moveBlend = Vector2.MoveTowards(moveBlend, targetMove, 4f * Time.deltaTime); // smoothed, so tapping keys doesn't snap the pose
        }
        SetAnimatorFloat(MoveXParameter, moveBlend.x);
        SetAnimatorFloat(MoveYParameter, moveBlend.y);

        // Diagonals (W+A, W+D, S+A, S+D) also turn the model a bit toward the walking side; straight A / D use the strafe clips instead.
        // Walking backwards flips it, so S+D turns the body so its back points down-right, where we are going.
        float targetYaw = 0f;                                                                    // no body turn...
        if (canTurnBody && faceCameraDirection) targetYaw = Mathf.Clamp(2f * moveBlend.x * moveBlend.y, -1f, 1f); // ...except on a diagonal
        float turnTime = Time.deltaTime;
        if (idleInDialogue) // standing still in a conversation: turn the body straight again, also while the game is frozen
        {
            targetYaw = 0f;
            turnTime = Time.unscaledDeltaTime;
        }
        bodyYawAmount = Mathf.MoveTowards(bodyYawAmount, targetYaw, 4f * turnTime);
        if (animator.transform != transform)
            animator.transform.localRotation = modelBaseRotation * Quaternion.Euler(0f, bodyYawAmount * bodyTurnAngle, 0f);
    }

    // These four skip a parameter the Animator Controller doesn't have, instead of filling the Console with warnings every frame.
    private void SetAnimatorFloat(int parameter, float value)
    {
        if (animatorParameters.Contains(parameter)) animator.SetFloat(parameter, value);
    }

    private void SetAnimatorBool(int parameter, bool value)
    {
        if (animatorParameters.Contains(parameter)) animator.SetBool(parameter, value);
    }

    private void SetAnimatorTrigger(int parameter)
    {
        if (animatorParameters.Contains(parameter)) animator.SetTrigger(parameter);
    }

    private void ResetAnimatorTrigger(int parameter)
    {
        if (animatorParameters.Contains(parameter)) animator.ResetTrigger(parameter);
    }

    // Returns the move we are doing, for its sound. Checked from most important to least important: the first match wins.
    private int ChooseAnimation()
    {
        if (IsDead) return deathHash;          // dead beats everything
        if (hitTimeLeft > 0f) return hitHash;  // just got hit (PlayHit)
        if (IsClimbing) return climbHash;      // holding on to a ladder
        if (isAttacking) return attackHash;    // swinging the sword (BeginAttack)
        if (IsDashing) return dashHash;        // dashing

        if (!IsGrounded) // in the air
        {
            if (VerticalVelocity > 0f) // going up
            {
                if (lastJumpWasAirJump) return doubleJumpHash;
                return jumpHash;
            }

            bool justLeftGround = Time.time - lastGroundedTime < 0.1f; // small drops (steps, slopes) last less than 0.1 s
            if (!justLeftGround) return fallHash; // really falling: play Fall. (Tiny drops fall through to Idle/Walk below so Fall doesn't flash)
        }

        float minSpeedSqr = idleSpeedThreshold * idleSpeedThreshold; // compare squared lengths: no square root needed
        if (HorizontalVelocity.sqrMagnitude < minSpeedSqr) return idleHash; // almost not moving
        if (IsSprinting) return runHash;
        return walkHash;
    }

    // Plays the sound of an animation when that animation starts. Called by UpdateAnimation every frame.
    private void UpdateSound(int animation)
    {
        if (GamePause.IsDialogueFreezing) // a conversation froze the game: the footsteps must not go on without moving
        {
            loopSource.Pause();
            return;
        }
        loopSource.UnPause(); // carry on afterwards (does nothing if it was not paused)

        if (animation == currentSound && !restartAnimation) return; // same animation as last frame: its sound is already playing
        currentSound = animation;                                  // remember it, so it starts only once

        AudioClip clip = GetSound(animation); // the clip from the Inspector slot (null = empty slot)
        bool loops = animation == idleHash || animation == walkHash || animation == runHash
                     || animation == fallHash || animation == climbHash; // these sounds repeat; the others play once

        if (loops)
        {
            loopSource.clip = clip;           // swap to the new loop (e.g. walk -> run)
            if (clip != null) loopSource.Play(); // start it
            else loopSource.Stop();           // empty slot: silence
        }
        else
        {
            loopSource.Stop();                                   // a jump, dash, swing... stops the footsteps
            if (clip != null) oneShotSource.PlayOneShot(clip);   // play it once (it doesn't cut off a sound already playing)
        }
    }

    // Returns the Inspector sound slot that belongs to an animation. Used by UpdateSound.
    private AudioClip GetSound(int animation)
    {
        if (animation == idleHash) return idleSound;
        if (animation == walkHash) return walkSound;
        if (animation == runHash) return runSound;
        if (animation == fallHash) return fallSound;
        if (animation == climbHash) return climbSound;
        if (animation == jumpHash) return jumpSound;
        if (animation == doubleJumpHash) return doubleJumpSound;
        if (animation == dashHash) return dashSound;
        if (animation == attackHash) return attackSound;
        if (animation == hitHash) return hitSound;
        if (animation == deathHash) return deathSound;
        return null; // an animation without a slot: no sound
    }

    // =====================================================================================
    // PUBLIC FUNCTIONS (the ONLY way other scripts change the player)
    // =====================================================================================

    // Uses up a recent jump press. JumpPad calls this so the press bounces off the pad instead of doing a normal jump.
    // How many double jumps were used since the player last stood on the ground (0 = still on the first jump).
    // CameraHeightFollow reads it, so the camera can follow the first jump a bit more than the double jump.
    public int AirJumpsUsed
    {
        get { return airJumpsUsed; }
    }

    public bool TryConsumeJumpPress(float bufferSeconds)
    {
        if (!IsPressRecent(jumpPressedTime, bufferSeconds)) return false; // no recent press
        jumpPressedTime = float.NegativeInfinity;                         // used up, so UpdateJump won't also use it
        return true;
    }

    // Uses up a recent attack press. PlayerSwordAttack calls this every frame to know when to swing.
    public bool TryConsumeAttackPress(float bufferSeconds)
    {
        if (!IsPressRecent(attackPressedTime, bufferSeconds)) return false; // no recent press
        attackPressedTime = float.NegativeInfinity;                         // used up
        return true;
    }

    // Forgets any attack press made so far. PlayerSwordAttack calls this so clicks during a swing are ignored.
    public void ClearAttackPress()
    {
        attackPressedTime = float.NegativeInfinity;
    }

    // Throws the player up to the given height and keeps the sideways speed. Used by PlayerStomp (bounce) and JumpPad.
    public void Launch(float heightMeters)
    {
        DoLaunch(heightMeters, false, Vector3.zero); // false = don't change the sideways speed
    }

    // Throws the player up AND sets a new sideways speed. Used by JumpPad (a pad that pushes you forward).
    public void Launch(float heightMeters, Vector3 newHorizontalVelocity)
    {
        DoLaunch(heightMeters, true, newHorizontalVelocity); // true = replace the sideways speed
    }

    // Grabs on to a ladder. Called by Ladder when we walk into it.
    public void StartClimbing(Ladder ladder)
    {
        if (IsDead) return; // the dead don't climb
        if (Time.time - lastLadderJumpTime < ladderJumpSeconds) return; // just jumped off: don't grab it again right away

        if (IsDashing) EndDash();      // grabbing a ladder stops a dash
        currentLadder = ladder;        // remember which ladder (Climb reads its speed)
        IsClimbing = true;             // Update now calls Climb instead of the normal movement
        VerticalVelocity = 0f;         // stop falling / rising the moment we grab it
        HorizontalVelocity = Vector3.zero; // and stop sliding sideways
        jumpCutAvailable = false;      // a jump that was going on is over
        ResetAnimatorTrigger(AttackParameter); // a swing that did not start yet must not start on the ladder
        PickClimbSide(ladder);         // which side of the ladder are we on? (Climb turns us to it)
        ladderJumpDirection = ladder.AwayFrom(transform.position); // away from the wall
        if (ladder.holdInMiddle) ladderJumpDirection = -climbFacing; // we face the ladder here, so straight backwards
        isLadderJumping = false;
        jumpPressedTime = float.NegativeInfinity; // a press from before the grab must not throw us off
    }

    // Lets go of a ladder. Called by Ladder when we leave it, by Climb at the bottom, and by Die.
    public void StopClimbing(Ladder ladder)
    {
        if (ladder != currentLadder) return; // that's not the ladder we're on (or we're on none): ignore

        if (IsClimbing && Mathf.Abs(moveInput.x) > 0.1f) lastLadderSideExitTime = Time.time; // moved off the side: UpdateJump allows a late jump
        currentLadder = null;                    // not holding any ladder now
        IsClimbing = false;                      // Update goes back to normal movement and gravity
    }

    // Starts a sword swing: aims, slows the player and plays the attack animation. Called by PlayerSwordAttack.
    // Returns false if the swing isn't allowed (dead, or holding on to a ladder).
    public bool BeginAttack(float moveSpeedMultiplier, bool lockRotation)
    {
        if (IsDead || IsClimbing) return false;

        Vector3 aim = moveDirection;                                          // aim where the stick points...
        if (faceCameraDirection && cameraTransform != null) aim = cameraForward; // ...or where the camera looks in camera-facing mode
        if (aim.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up); // snap to face it instantly

        isAttacking = true;                                       // ApplyHorizontal, UpdateSprint and ChooseAnimation check this
        attackSpeedMultiplier = Mathf.Clamp01(moveSpeedMultiplier); // 0..1, used in ApplyHorizontal
        rotationLocked = lockRotation;                            // Rotate checks this
        restartAnimation = true;                                  // play the attack sound again (for a second swing in a row)
        SetAnimatorTrigger(AttackParameter);                      // the Attack arrow fires
        return true;
    }

    // Ends the sword swing. Called by PlayerSwordAttack, and by Die.
    public void EndAttack()
    {
        isAttacking = false;
        attackSpeedMultiplier = 1f; // full speed again
        rotationLocked = false;     // can turn again
    }

    // Plays the Hit animation. Hook it to Damageable -> On Damaged in the Inspector.
    public void PlayHit()
    {
        if (IsDead) return;
        hitTimeLeft = hitAnimationSeconds; // ChooseAnimation plays Hit while this is above 0 (counted down in Update)
        restartAnimation = true;           // play its sound again if we get hit twice quickly
        SetAnimatorTrigger(HitParameter);  // the Hit arrow fires
    }

    // Stops all control and plays the Death animation. Hook it to Damageable -> On Died in the Inspector.
    public void Die()
    {
        if (IsDead) return; // already dead

        if (IsDashing) EndDash();
        if (IsClimbing) StopClimbing(currentLadder); // let go of the ladder, so the Death animation plays and we fall
        EndAttack();
        IsSprinting = false;
        IsDead = true; // ReadMoveInput, Update, Rotate, ChooseAnimation and the public functions all check this
    }

    // Instantly moves the player and clears its speed. Called by BossRoundFight (round start / after falling).
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        // A CharacterController puts the player back where IT thinks it is, so it has to be off while we move.
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;

        if (IsDashing) EndDash();
        HorizontalVelocity = Vector3.zero; // no leftover speed after the teleport
        VerticalVelocity = 0f;
        isOnEdge = false;                  // don't carry an edge push over to the new place
        edgePushVelocity = Vector3.zero;
        isLedgeLifting = false;            // ...or a ledge lift
        isLadderJumping = false;           // ...or a leap off a ladder

        // A teleport is a fresh start: give back the jumps and dashes, so a respawn never leaves the player
        // unable to jump (they may have used them all while falling).
        groundJumpAvailable = true;
        airJumpsUsed = 0;
        airDashesUsed = 0;
        jumpCutAvailable = false;
        lastLaunchTime = float.NegativeInfinity; // ground snapping works right away again
    }

    // =====================================================================================
    // EDGE HELP
    // =====================================================================================

    // Jumped (or fell) into the side of a box whose top is lower than the middle of the body?
    // Start a lift that raises the feet to exactly the box's top (UpdateLedgeLift does the lifting).
    // Called by Update every frame, right after the move (it needs the wall found during that move).
    private void TryLedgeLift()
    {
        if (isLedgeLifting) return;                                                     // already being lifted
        if (IsGrounded || IsDashing || IsDead || !touchedWall || !hasMoveInput) return; // only in the air, pushing into a wall
        if (Vector3.Dot(moveDirection.normalized, -wallNormal) < 0.5f) return;          // the stick points along the wall, not into it
        if (Time.time - lastLedgeLiftTime < 0.25f) return;                              // just lifted: one lift per bump

        float scale = transform.lossyScale.y;                          // the capsule grows with the object's scale
        float height = controller.height * scale;
        float radius = controller.radius * scale;
        Vector3 center = transform.TransformPoint(controller.center);  // the middle of the capsule, in the world
        float feetY = center.y - height * 0.5f;                        // the bottom of the capsule
        float maxRise = height * ledgeLiftHeightFraction;              // the highest top we help with (0.5 = the middle of the body)

        // Look down onto the box from just above "maxRise", a little way past the wall: is there a top within reach?
        Vector3 probe = new Vector3(center.x, feetY + maxRise, center.z) - wallNormal * (radius + controller.skinWidth * scale + 0.05f);
        RaycastHit top;
        if (!Physics.Raycast(probe, Vector3.down, out top, maxRise, groundMask, QueryTriggerInteraction.Ignore)) return; // the wall is too tall (or nothing there)
        if (Vector3.Angle(top.normal, Vector3.up) > controller.slopeLimit) return; // the top is too steep to stand on

        float rise = top.point.y - feetY;   // how far the feet must go up to reach the top
        if (rise <= 0.01f) return;          // already above it: nothing to help with

        // Is there room for the whole body on top? (a low ceiling or another wall above the box = no lift)
        Vector3 bottomSphere = new Vector3(probe.x, top.point.y + ledgeLiftExtraHeight + radius, probe.z);
        Vector3 topSphere = bottomSphere + Vector3.up * Mathf.Max(0f, height - 2f * radius);
        if (Physics.CheckCapsule(bottomSphere, topSphere, radius * 0.9f, groundMask, QueryTriggerInteraction.Ignore)) return;

        // Start the lift. UpdateLedgeLift raises the feet to exactly this height, then moves the player onto the box.
        isLedgeLifting = true;
        ledgeLiftTargetFeetY = top.point.y + ledgeLiftExtraHeight;
        ledgeLiftDirection = -wallNormal;
        ledgeLiftStartTime = Time.time;
        jumpCutAvailable = false;           // letting go of jump must not cancel the lift halfway
    }

    // Runs the lift started by TryLedgeLift. Called by Update every frame, after gravity and before the move.
    // 1. Rise at ledgeLiftSpeed, slowing down at the end so the feet stop EXACTLY at the target height (no overshoot).
    // 2. Then stay at that height while moving toward the box, until the body is over its top. Gravity then drops
    //    the player the last couple of centimeters onto it.
    private void UpdateLedgeLift(float deltaTime)
    {
        if (!isLedgeLifting) return;

        if (IsDead || Time.time - ledgeLiftStartTime > 0.6f) // dead, or the lift couldn't finish (something in the way): let go
        {
            isLedgeLifting = false;
            lastLedgeLiftTime = Time.time;
            return;
        }

        // Keep moving toward the box at least a little, so the player ends up on it instead of beside it.
        float speedTowardBox = Vector3.Dot(HorizontalVelocity, ledgeLiftDirection);
        if (speedTowardBox < ledgeLiftForwardSpeed) HorizontalVelocity += ledgeLiftDirection * (ledgeLiftForwardSpeed - speedTowardBox);

        float remaining = ledgeLiftTargetFeetY - FeetHeight(); // how far the feet still have to go up
        if (remaining > 0.001f)
        {
            VerticalVelocity = Mathf.Min(ledgeLiftSpeed, remaining / deltaTime); // the last step is exactly what's left, so it never goes higher
            return;
        }

        VerticalVelocity = 0f;                // at the right height: hold it while moving over the box
        if (!CenterIsOverGround()) return;    // not over the top yet

        isLedgeLifting = false;               // over the top: done. Gravity sets the player down next frame
        lastLedgeLiftTime = Time.time;
    }

    // Walking over a bump or down a slope can leave a tiny gap under the feet for one frame. This moves the player down
    // onto the ground below (at most groundSnapDistance), so they stay grounded. Called by UpdateGrounded.
    // Returns true if the player is standing on the ground again.
    private bool TrySnapToGround()
    {
        if (!snapToGround || IsDead || isLedgeLifting) return false;
        if (VerticalVelocity > 0f) return false; // going up (jump, jump pad, bounce): never pull down
        if (Time.time - lastLaunchTime < 0.3f) return false; // just jumped or got launched (jump pad, stomp bounce): leave it alone for a moment

        RaycastHit hit;
        if (!CastGround(groundSnapDistance, out hit)) return false; // no flat-enough ground close below: a real fall (or a ledge)

        CollisionFlags flags = controller.Move(Vector3.down * hit.distance); // the CharacterController stops by itself when the feet touch
        if ((flags & CollisionFlags.Below) != 0) touchedBelow = true;
        return VerticalVelocity <= 0f; // a jump pad can fire while we move down onto it: then we are flying, not standing
    }

    // The height of the bottom of the capsule (the feet), in the world.
    private float FeetHeight()
    {
        Vector3 center = transform.TransformPoint(controller.center);  // the middle of the capsule, in the world
        return center.y - controller.height * transform.lossyScale.y * 0.5f;
    }

    // True if the ground is right under the middle of the capsule, i.e. more than half of the body is over it.
    // Used by UpdateGrounded to decide whether an edge push goes onto the box or off it.
    private bool CenterIsOverGround()
    {
        float scale = transform.lossyScale.y;
        Vector3 center = transform.TransformPoint(controller.center);   // the middle of the capsule, in the world
        float distance = controller.height * scale * 0.5f + controller.skinWidth * scale + groundCheckDistance + 0.05f; // middle -> just below the feet
        return Physics.Raycast(center, Vector3.down, distance, groundMask, QueryTriggerInteraction.Ignore);
    }

    // =====================================================================================
    // HELPERS (small tools used by the code above)
    // =====================================================================================

    // True if a button was pressed less than windowSeconds ago. Used by UpdateJump, UpdateDash and the TryConsume functions.
    private bool IsPressRecent(float pressedTime, float windowSeconds)
    {
        return Time.time - pressedTime <= windowSeconds; // NegativeInfinity (no press) gives a huge number, so it's always false
    }

    // The upward speed needed to reach a height. From physics: v = square root of (2 x gravity x height).
    // Used by Jump and DoLaunch.
    private float JumpSpeed(float heightMeters)
    {
        return Mathf.Sqrt(2f * gravity * heightMeters);
    }

    // Removes the up/down part of a direction and makes it length 1 (or zero if nothing is left).
    // Used by ReadMoveInput for the camera directions.
    private Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;                                    // remove up/down
        if (direction.sqrMagnitude < 0.0001f) return Vector3.zero; // straight up/down: no flat direction
        return direction.normalized;                         // length 1
    }

    // Shared code of both Launch functions.
    private void DoLaunch(float heightMeters, bool setHorizontal, Vector3 newHorizontalVelocity)
    {
        if (IsDead) return;

        if (IsDashing) EndDash();                 // a launch cancels a dash
        isLedgeLifting = false;                   // ...and a ledge lift (a jump pad or stomp bounce takes over)
        isLadderJumping = false;                  // ...and a leap off a ladder
        VerticalVelocity = JumpSpeed(heightMeters); // throw upward
        lastLaunchTime = Time.time;                 // ground snapping must leave this launch alone

        if (setHorizontal) // the two-value Launch also replaces the sideways speed
        {
            newHorizontalVelocity.y = 0f;               // sideways only
            HorizontalVelocity = newHorizontalVelocity;
        }

        jumpCutAvailable = false;   // letting go of jump must NOT shorten a launch: it always reaches full height
        lastJumpWasAirJump = false; // play the normal Jump animation
        restartAnimation = true;    // play the jump sound again (each stomp bounce plays it)
        SetAnimatorTrigger(JumpParameter); // the Jump arrow fires
        if (Launched != null) Launched();  // tell the effects about the launch
    }

    // Throws an invisible ball down from our feet and returns true if it hits flat-enough ground.
    // extraDistance = how much further than normal to look (WillLandBeforeBufferEnds looks further ahead).
    // This is the only physics query this script does each frame.
    private bool CastGround(float extraDistance)
    {
        RaycastHit hit;
        return CastGround(extraDistance, out hit);
    }

    // Same as above, but also gives back what the ball hit (TrySnapToGround needs how far away it is).
    private bool CastGround(float extraDistance, out RaycastHit hit)
    {
        // The CharacterController's size grows with the object's scale, so the ball must grow too.
        float scale = transform.lossyScale.y;
        float radius = controller.radius * scale;   // the capsule's real radius
        float castRadius = radius * 0.9f;           // the ball is slightly thinner than the capsule, so walls beside us don't count as ground

        Vector3 capsuleCenter = transform.TransformPoint(controller.center);              // the middle of the capsule, in the world
        float centerToBottomSphere = controller.height * 0.5f * scale - radius;          // from the middle down to the center of the round bottom
        Vector3 start = capsuleCenter + Vector3.down * centerToBottomSphere;             // the ball starts at the capsule's round bottom

        float distance = (radius - castRadius) + controller.skinWidth * scale + groundCheckDistance + extraDistance; // how far down to look

        bool hitSomething = Physics.SphereCast(start, castRadius, Vector3.down, out hit, distance, groundMask, QueryTriggerInteraction.Ignore); // triggers (pickups, zones) are ignored
        if (!hitSomething) return false; // nothing below us

        return Vector3.Angle(hit.normal, Vector3.up) <= controller.slopeLimit; // only ground flatter than the CharacterController's slope limit counts
    }

    // Turns a move's name into its number. Called in Start.
    private int GetStateHash(string stateName)
    {
        return Animator.StringToHash(stateName); // name -> number (done once, so Update never works with strings)
    }

    // Remembers which parameters the Animator Controller has, and warns once about each missing one. Called in Start.
    private void FindAnimatorParameters()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return; // nothing to animate

        foreach (AnimatorControllerParameter parameter in animator.parameters) animatorParameters.Add(parameter.nameHash);

        foreach (string parameterName in ParameterNames)
        {
            if (animatorParameters.Contains(Animator.StringToHash(parameterName))) continue;
            Debug.LogWarning(name + ": the Animator Controller has no parameter called '" + parameterName + "', so arrows can't use it.", this);
        }
    }

    // Finds the model's Animator and prepares it. Called in Awake.
    private void SetUpAnimator()
    {
        if (animator == null) // not dragged in: search for it
        {
            Animator[] found = GetComponentsInChildren<Animator>(); // every Animator on us and our children (done once, here)
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i].gameObject == gameObject) continue; // prefer the model (a child) over this object
                animator = found[i];
                break;                                           // first child Animator is enough
            }
            if (animator == null) animator = GetComponent<Animator>(); // no child had one: try this object
        }

        if (animator == null) // still nothing
        {
            Debug.LogWarning(name + ": no Animator found on the model, so the player moves without animations.", this);
            return;
        }

        if (animatorController != null) animator.runtimeAnimatorController = animatorController; // put our controller on it, if one was given

        animator.applyRootMotion = false; // this script moves the player; if the animation moved it too, the two would fight
        modelBaseRotation = animator.transform.localRotation; // remember the model's own rotation, so the body turn (UpdateAnimation) adds to it
    }

    // Gives each button default keys, but only if none were set in the Inspector. Called in Awake.
    private void AddDefaultBindings()
    {
        if (moveAction.bindings.Count == 0) // no move keys set
        {
            moveAction.AddCompositeBinding("2DVector") // 4 keys combined into one (x, y) value
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector") // the arrow keys too
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick"); // and the gamepad stick
        }

        if (jumpAction.bindings.Count == 0)
        {
            jumpAction.AddBinding("<Keyboard>/space");
            jumpAction.AddBinding("<Gamepad>/buttonSouth");
        }

        if (sprintAction.bindings.Count == 0)
        {
            sprintAction.AddBinding("<Keyboard>/leftShift");
            sprintAction.AddBinding("<Gamepad>/leftStickPress");
        }

        if (dashAction.bindings.Count == 0)
        {
            dashAction.AddBinding("<Keyboard>/q");
            dashAction.AddBinding("<Gamepad>/buttonEast");
        }

        if (attackAction.bindings.Count == 0)
        {
            attackAction.AddBinding("<Mouse>/leftButton");
            attackAction.AddBinding("<Keyboard>/j");
            attackAction.AddBinding("<Gamepad>/buttonWest");
        }
    }
}
