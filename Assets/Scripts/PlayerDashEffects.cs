using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem; // gamepad rumble

// PLAYER DASH EFFECTS
// Put this script on the Player (next to PlayerController). It only LISTENS to the dash and adds the "feel";
// it never moves the player. Everything here can be switched off or tuned in the Inspector.
//
// The idea: Caleb is a little plastic (celluloid) doll in a Victorian world who believes he's an ordinary boy.
// He dashes like a proper young fencer, but his body gives him away - hollow clicks and tocks, a glossy glint,
// a stop that's a little too abrupt. Nothing glows or looks high-tech.
//
//   Wind-up (dash pressed, "en garde")  -> a small plastic click as the joints lock into the stance
//   Launch (the flèche)
//       - a hollow plastic tock + a short cloth whoosh (random pick, random pitch)
//       - a glint sliding across his glossy head
//       - a puff of floor dust (on the ground)
//       - the camera lurches back a touch and springs forward (CameraFeel.Jolt), and one short "knock" of rumble
//   During the dash
//       - sepia afterimages, like the smear of a moving figure on a long-exposure Victorian photograph
//   Stop (dash over, on the ground)
//       - a tock + a small squeak and creak, a little dust, and a smaller camera lurch forward
//
// The materials and sounds are filled in by Tools > Player > Set Up Dash Effects (PlayerDashFeelSetup).
[RequireComponent(typeof(PlayerController))]
public class PlayerDashEffects : MonoBehaviour
{
    [Header("Materials (filled in by Tools > Player > Set Up Dash Effects)")]
    public Material glintMaterial;  // additive four-point star: the glint on his glossy surface
    public Material dustMaterial;   // see-through soft dot: dust puffs
    public Material ghostMaterial;  // see-through unlit: the long-exposure afterimages

    [Header("Sounds")]
    public AudioClip[] windupClicks;   // en garde: joints clicking into place
    public AudioClip[] launchTocks;    // hollow plastic tock as he springs off
    public AudioClip[] launchWhooshes; // short cloth whoosh
    public AudioClip[] stopTocks;      // landing tock
    public AudioClip[] stopSqueaks;    // a small squeak as the feet catch
    public AudioClip stopCreak;        // a long creak; only its start is played
    [Range(0f, 1f)] public float clickVolume = 0.45f;
    [Range(0f, 1f)] public float tockVolume = 0.8f;
    [Range(0f, 1f)] public float whooshVolume = 0.45f;
    [Range(0f, 1f)] public float squeakVolume = 0.5f;
    [Range(0f, 1f)] public float creakVolume = 0.3f;
    public float creakSeconds = 0.35f;
    public Vector2 plasticPitch = new Vector2(1.35f, 1.6f); // pitched up: a small, light, hollow body
    public Vector2 whooshPitch = new Vector2(0.85f, 0.95f); // pitched down: cloth, not air

    [Header("Camera")]
    public float launchJoltMeters = 0f;      // the camera lurches back this much as he springs off (0 = off: the camera already trails the burst)
    public float launchJoltSeconds = 0.22f;
    public float stopJoltMeters = 0.06f;     // ...and forward as he stops
    public float stopJoltSeconds = 0.2f;

    [Header("Glint")]
    public bool glint = false; // the star sparkle on his head at dash launch (off)
    public Color glintColor = new Color(1f, 0.96f, 0.86f, 1f);
    public float glintSize = 0.45f;
    public float glintSeconds = 0.16f;
    public float glintSlideSpeed = 2.5f; // how fast the glint slides across him (m/s, sideways on screen)

    [Header("Dust (ground only)")]
    public int launchDust = 8;
    public int stopDust = 6;
    public Color dustColor = new Color(0.62f, 0.57f, 0.5f, 0.5f);

    [Header("Long-exposure afterimages")]
    public bool afterimages = false; // off by default: trailing copies can read as rendering lag
    public float afterimageInterval = 0.1f; // seconds between copies (2-3 per dash)
    public float afterimageFadeSeconds = 0.26f;
    public Color afterimageColor = new Color(0.6f, 0.47f, 0.32f, 0.3f); // sepia

    [Header("Gamepad rumble (a single knock)")]
    [Range(0f, 1f)] public float rumbleLow = 0.35f;
    [Range(0f, 1f)] public float rumbleHigh = 0.1f;
    public float rumbleSeconds = 0.05f;

    private PlayerController player;
    private Animator animator;
    private ParticleSystem glints, dust;
    private readonly AudioSource[] voices = new AudioSource[4];
    private int nextVoice;
    private AudioSource creakSource;
    private bool launched;           // true between launch and end
    private bool stopPending;        // the dash just ended: decide next frame if it was a stop on the ground
    private float nextAfterimageTime;
    private float creakStopTime = -1f;
    private float rumbleStopTime = -1f;

    // Afterimages are drawn directly (no GameObjects): a baked copy of each body mesh, where it was, fading out.
    private class Ghost
    {
        public readonly List<Mesh> meshes = new List<Mesh>();      // one per skinned mesh (owned, reused)
        public readonly List<Mesh> drawMeshes = new List<Mesh>();  // what to draw: baked meshes and the weapon's mesh
        public readonly List<Matrix4x4> matrices = new List<Matrix4x4>();
        public float bornTime = float.NegativeInfinity;
        public Vector3 origin;   // where the player was when it was taken
    }
    private readonly List<Ghost> ghosts = new List<Ghost>();
    private const int MaxGhosts = 6;
    private MaterialPropertyBlock ghostProps;
    private bool ownsGhostMaterial;       // ghostMaterial was replaced by a runtime copy that we must destroy
    private SkinnedMeshRenderer[] skinnedMeshes;
    private MeshFilter[] heldMeshes;      // non-skinned meshes on the model (the weapon)
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        // A few sources made once, used in turn: each sound gets its own pitch without adding components mid-dash.
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
        }
        creakSource = gameObject.AddComponent<AudioSource>();
        creakSource.playOnAwake = false;
        ghostProps = new MaterialPropertyBlock();
    }

    private void Start()
    {
        animator = player.animator != null ? player.animator : GetComponentInChildren<Animator>();
        Transform root = animator != null ? animator.transform : transform;
        skinnedMeshes = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        heldMeshes = root.GetComponentsInChildren<MeshFilter>(true);

        // Load every dash sound now, so the first dash (or first stop) doesn't stall while a clip loads from disk.
        foreach (AudioClip[] group in new[] { windupClicks, launchTocks, launchWhooshes, stopTocks, stopSqueaks, new[] { stopCreak } })
        {
            if (group == null) continue;
            foreach (AudioClip clip in group)
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        if (ghostMaterial != null)
        {
            // A copy with depth writing on, so each afterimage hides its own insides and reads as one clean
            // silhouette (URP keeps switching it off on see-through material assets, so it's done here).
            ghostMaterial = new Material(ghostMaterial) { name = ghostMaterial.name + " (runtime)" };
            ghostMaterial.SetFloat("_ZWrite", 1f);
            ownsGhostMaterial = true;
        }

        glints = MakeSystem("Dash Glint", glintMaterial);
        ParticleSystem.SizeOverLifetimeModule glintSize = glints.sizeOverLifetime;
        glintSize.enabled = true;
        glintSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.1f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f))); // flashes up, shrinks away

        dust = MakeSystem("Dash Dust", dustMaterial);
        ParticleSystem.LimitVelocityOverLifetimeModule drag = dust.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.2f;
        drag.dampen = 0.08f;
        ParticleSystem.SizeOverLifetimeModule dustSize = dust.sizeOverLifetime;
        dustSize.enabled = true;
        dustSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.5f)); // puffs grow as they spread
        ParticleSystem.ColorOverLifetimeModule fade = dust.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
    }

    private void OnEnable()
    {
        if (player == null) player = GetComponent<PlayerController>();
        player.DashWindupStarted += OnWindup;
        player.DashLaunched += OnLaunch;
        player.DashEnded += OnEnd;
    }

    private void OnDisable()
    {
        player.DashWindupStarted -= OnWindup;
        player.DashLaunched -= OnLaunch;
        player.DashEnded -= OnEnd;
        StopRumble();
        launched = false;
        stopPending = false;
    }

    private void OnDestroy()
    {
        foreach (Ghost ghost in ghosts) foreach (Mesh mesh in ghost.meshes) Destroy(mesh);
        if (ownsGhostMaterial) Destroy(ghostMaterial);
    }

    // =====================================================================================
    // DASH EVENTS
    // =====================================================================================

    private void OnWindup()
    {
        Play(windupClicks, clickVolume, plasticPitch);
    }

    private void OnLaunch()
    {
        launched = true;
        Vector3 direction = player.DashDirection;

        Play(launchTocks, tockVolume, plasticPitch);
        Play(launchWhooshes, whooshVolume, whooshPitch);
        if (glint) EmitGlint(direction);
        if (player.IsGrounded) EmitDust(launchDust, -direction, 1f);
        CameraFeel.Jolt(-direction * launchJoltMeters, launchJoltSeconds);
        StartRumble();
        nextAfterimageTime = Time.time + afterimageInterval * 0.5f; // the first copy a moment after the burst
    }

    private void OnEnd()
    {
        if (!launched) return; // cancelled during the wind-up: nothing was started
        launched = false;
        stopPending = true; // a jump may have ended it: check next frame whether he's still on the ground
    }

    private void Stop()
    {
        Vector3 direction = player.DashDirection;
        Play(stopTocks, tockVolume * 0.8f, plasticPitch);
        Play(stopSqueaks, squeakVolume, plasticPitch);
        if (stopCreak != null && creakVolume > 0f)
        {
            creakSource.clip = stopCreak;
            creakSource.volume = creakVolume;
            creakSource.pitch = Random.Range(plasticPitch.x, plasticPitch.y);
            creakSource.time = 0f;
            creakSource.Play();
            creakStopTime = Time.unscaledTime + creakSeconds;
        }
        EmitDust(stopDust, direction, 0.6f); // a little skid puff ahead
        CameraFeel.Jolt(direction * stopJoltMeters, stopJoltSeconds);
        StartRumble();
    }

    // =====================================================================================
    // EVERY FRAME
    // =====================================================================================

    private void Update()
    {
        if (stopPending)
        {
            stopPending = false;
            if (player.IsGrounded && !player.IsDashing && !player.IsDead && player.VerticalVelocity <= 0.01f) Stop();
        }

        if (launched && player.IsDashing && afterimages && Time.time >= nextAfterimageTime)
        {
            nextAfterimageTime = Time.time + afterimageInterval;
            SnapshotGhost();
        }

        if (creakStopTime > 0f)
        {
            float left = creakStopTime - Time.unscaledTime;
            if (left <= 0f) { creakSource.Stop(); creakStopTime = -1f; }
            else if (left < 0.1f) creakSource.volume = creakVolume * left / 0.1f; // quick fade instead of a click
        }

        if (rumbleStopTime > 0f && Time.unscaledTime >= rumbleStopTime) StopRumble();
    }

    private void LateUpdate()
    {
        DrawGhosts();
    }

    // =====================================================================================
    // SOUND
    // =====================================================================================

    private void Play(AudioClip[] clips, float volume, Vector2 pitch)
    {
        if (clips == null || clips.Length == 0 || volume <= 0f) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;
        // Sources are used in turn (the oldest sound gets cut if more than voices.Length overlap, which is fine here).
        AudioSource source = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        source.Stop();
        source.clip = clip;
        source.volume = volume;
        source.pitch = Random.Range(pitch.x, pitch.y);
        source.Play();
    }

    // =====================================================================================
    // AFTERIMAGES
    // =====================================================================================

    private void SnapshotGhost()
    {
        if (ghostMaterial == null || skinnedMeshes == null) return;

        Ghost ghost = null;
        foreach (Ghost g in ghosts) if (Time.time - g.bornTime >= afterimageFadeSeconds) { ghost = g; break; } // a faded one to reuse
        if (ghost == null)
        {
            if (ghosts.Count >= MaxGhosts) return;
            ghost = new Ghost();
            ghosts.Add(ghost);
        }

        ghost.drawMeshes.Clear();
        ghost.matrices.Clear();
        int meshIndex = 0;
        foreach (SkinnedMeshRenderer skinned in skinnedMeshes)
        {
            if (skinned == null || !skinned.enabled || !skinned.gameObject.activeInHierarchy) continue;
            if (meshIndex >= ghost.meshes.Count) ghost.meshes.Add(new Mesh { name = "Dash Afterimage" });
            Mesh mesh = ghost.meshes[meshIndex++];
            skinned.BakeMesh(mesh, true); // includes the renderer's own scale, but not its parents'
            Transform t = skinned.transform;
            Matrix4x4 parent = t.parent != null ? t.parent.localToWorldMatrix : Matrix4x4.identity;
            ghost.drawMeshes.Add(mesh);
            ghost.matrices.Add(parent * Matrix4x4.TRS(t.localPosition, t.localRotation, Vector3.one));
        }
        foreach (MeshFilter held in heldMeshes) // the weapon
        {
            if (held == null || held.sharedMesh == null || !held.gameObject.activeInHierarchy) continue;
            Renderer heldRenderer = held.GetComponent<Renderer>();
            if (heldRenderer == null || !heldRenderer.enabled) continue;
            ghost.drawMeshes.Add(held.sharedMesh);
            ghost.matrices.Add(held.transform.localToWorldMatrix);
        }
        ghost.bornTime = Time.time;
        ghost.origin = transform.position;
    }

    private void DrawGhosts()
    {
        if (ghostMaterial == null) return;
        foreach (Ghost ghost in ghosts)
        {
            float age = Time.time - ghost.bornTime;
            if (age < 0f || age >= afterimageFadeSeconds) continue;
            float fade = 1f - age / afterimageFadeSeconds;
            Color color = afterimageColor;
            // Only visible once he has moved off it: a copy drawn on top of him would tint the real Caleb.
            float separation = Vector3.Distance(transform.position, ghost.origin);
            color.a *= fade * Mathf.Clamp01((separation - 0.9f) / 0.8f);
            if (color.a <= 0.001f) continue;
            ghostProps.SetColor(BaseColorId, color);
            var renderParams = new RenderParams(ghostMaterial)
            {
                matProps = ghostProps,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                layer = gameObject.layer
            };
            for (int i = 0; i < ghost.drawMeshes.Count; i++)
            {
                Mesh mesh = ghost.drawMeshes[i];
                for (int sub = 0; sub < mesh.subMeshCount; sub++) Graphics.RenderMesh(renderParams, mesh, sub, ghost.matrices[i]);
            }
        }
    }

    // =====================================================================================
    // PARTICLES
    // =====================================================================================

    // A star-shaped glint on his head, on the side facing the camera. It travels with him (same velocity as the
    // dash) and slides sideways across him, like light catching a glossy surface.
    private void EmitGlint(Vector3 direction)
    {
        Transform head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        Camera view = Camera.main;
        if (head == null) return;
        Vector3 toCamera = view != null ? (view.transform.position - head.position).normalized : -direction;
        Vector3 across = view != null ? view.transform.right : Vector3.Cross(Vector3.up, direction);
        var emit = new ParticleSystem.EmitParams
        {
            position = head.position + toCamera * 0.25f - across * 0.12f,
            velocity = direction * player.dashSpeed + across * glintSlideSpeed,
            startLifetime = glintSeconds,
            startSize = glintSize,
            rotation = Random.Range(-15f, 15f),
            startColor = glintColor
        };
        glints.Emit(emit, 1);
    }

    // Dust puffs along the ground, mostly toward 'direction', spreading sideways.
    private void EmitDust(int count, Vector3 direction, float strength)
    {
        Vector3 feet = transform.position + Vector3.up * 0.1f;
        for (int i = 0; i < count; i++)
        {
            Vector3 spread = Quaternion.AngleAxis(Random.Range(-70f, 70f), Vector3.up) * direction;
            var emit = new ParticleSystem.EmitParams
            {
                position = feet + spread * Random.Range(0f, 0.3f),
                velocity = (spread * Random.Range(1.5f, 3.2f) + Vector3.up * Random.Range(0.2f, 0.8f)) * strength,
                startLifetime = Random.Range(0.35f, 0.6f),
                startSize = Random.Range(0.45f, 0.85f) * Mathf.Lerp(0.6f, 1f, strength),
                rotation = Random.Range(0f, 360f),
                startColor = dustColor
            };
            dust.Emit(emit, 1);
        }
    }

    private ParticleSystem MakeSystem(string objectName, Material material)
    {
        var holder = new GameObject(objectName);
        holder.transform.SetParent(transform, false);
        var system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // particles stay where they were left
        main.maxParticles = 100;
        main.startSpeed = 0f;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false; // everything is emitted by hand
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        system.Play(); // must be playing for hand-emitted particles to move
        return system;
    }

    // =====================================================================================
    // RUMBLE
    // =====================================================================================

    private void StartRumble()
    {
        if (rumbleSeconds <= 0f || Gamepad.current == null) return;
        Gamepad.current.SetMotorSpeeds(rumbleLow, rumbleHigh);
        rumbleStopTime = Time.unscaledTime + rumbleSeconds;
    }

    private void StopRumble()
    {
        if (rumbleStopTime < 0f) return;
        rumbleStopTime = -1f;
        if (Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0f, 0f);
    }
}
