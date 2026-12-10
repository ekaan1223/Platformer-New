using Unity.Cinemachine; // gives us access to Cinemachine classes (CinemachineExtension, CameraState, etc.)
using UnityEngine;       // gives us access to Unity classes (Vector3, Quaternion, Mathf, Time, etc.)

// CAMERA FEEL
// Put this script on the "FreeLook Camera" object (next to CameraCollision). It adds short "juice" to the camera:
//   - Shake:   a quick, fading wobble (dash bursts, heavy landings, hits...)
//   - Jolt:    one push in a direction that springs back (the whole "stage" lurching)
//   - FOV kick: the view widens for a moment and eases back, which makes a burst of speed feel faster
//
// Any script can ask for them, without needing a reference to the camera:
//   CameraFeel.Shake(0.06f, 0.18f);
//   CameraFeel.FovKick(6f, 0.06f, 0.12f, 0.3f);
//
// Both are worked out from the time they started, so it doesn't matter how often Cinemachine calls us per frame.
// They use the game's time, so they pause with the game.
public class CameraFeel : CinemachineExtension
{
    [Tooltip("Multiplies every shake. 0 = no shake at all (an accessibility option, for example).")]
    [Range(0f, 2f)] public float shakeStrength = 1f;

    [Tooltip("Multiplies every FOV kick. 0 = the field of view never changes.")]
    [Range(0f, 2f)] public float fovKickStrength = 1f;

    [Tooltip("How much the shake also tilts the camera (degrees per meter of shake). 0 = position only.")]
    public float shakeTiltDegrees = 12f;

    // The current shake and kick, shared by every camera (there's only one player camera at a time).
    private static float shakeStartTime = float.NegativeInfinity;
    private static float shakeSeconds;
    private static float shakeAmplitude;   // meters at the start; fades to 0
    private static float shakeFrequency;   // wobbles per second

    private static float kickStartTime = float.NegativeInfinity;
    private static float kickDegrees;
    private static float kickIn, kickHold, kickOut;

    // Shakes the camera: 'amplitude' meters at the start, fading out over 'seconds'.
    // A new shake only replaces the current one if it is stronger right now, so a small shake never cuts a big one short.
    public static void Shake(float amplitude, float seconds, float frequency = 28f)
    {
        if (seconds <= 0f || amplitude <= 0f) return;
        if (CurrentShake() > amplitude) return;
        shakeStartTime = Time.time;
        shakeSeconds = seconds;
        shakeAmplitude = amplitude;
        shakeFrequency = frequency;
    }

    // Jolts the camera: it's pushed by 'offset' (world meters, e.g. backward = the stage lurching) almost at once,
    // then springs back over 'seconds'. A newer jolt replaces the current one.
    public static void Jolt(Vector3 offset, float seconds)
    {
        if (seconds <= 0f) return;
        joltStartTime = Time.time;
        joltOffset = offset;
        joltSeconds = seconds;
    }

    private static float joltStartTime = float.NegativeInfinity;
    private static Vector3 joltOffset;
    private static float joltSeconds;

    // The jolt's offset right now: up to full in the first ~15% of the time, then back to 0 with a small rebound.
    private static Vector3 CurrentJolt()
    {
        float t = Time.time - joltStartTime;
        if (t < 0f || t >= joltSeconds) return Vector3.zero;
        float x = t / joltSeconds;
        float shape = x < 0.15f ? x / 0.15f : Mathf.Cos((x - 0.15f) / 0.85f * Mathf.PI * 1.5f) * (1f - x); // out, back past 0 a little, settle
        return joltOffset * shape;
    }

    // Widens the view by 'degrees': eases in over 'inSeconds', holds, then eases back over 'outSeconds'.
    public static void FovKick(float degrees, float inSeconds, float holdSeconds, float outSeconds)
    {
        kickStartTime = Time.time;
        kickDegrees = degrees;
        kickIn = Mathf.Max(0.0001f, inSeconds);
        kickHold = Mathf.Max(0f, holdSeconds);
        kickOut = Mathf.Max(0.0001f, outSeconds);
    }

    // Eases a running FOV kick back out now (for example when the dash ends early).
    public static void ReleaseFovKick()
    {
        float t = Time.time - kickStartTime;
        if (t < kickIn + kickHold) kickHold = Mathf.Max(0f, t - kickIn); // skip the rest of the hold; the ease-out starts now
    }

    // How strong the shake is right now (meters).
    private static float CurrentShake()
    {
        float t = Time.time - shakeStartTime;
        if (t < 0f || t >= shakeSeconds) return 0f;
        float fade = 1f - t / shakeSeconds;
        return shakeAmplitude * fade * fade; // fades fast, then gently
    }

    // How many degrees the view is widened right now.
    private static float CurrentKick()
    {
        float t = Time.time - kickStartTime;
        if (t < 0f) return 0f;
        if (t < kickIn) { float x = t / kickIn; return kickDegrees * (1f - (1f - x) * (1f - x)); }  // quick ease-out in
        t -= kickIn;
        if (t < kickHold) return kickDegrees;
        t -= kickHold;
        if (t < kickOut) { float x = t / kickOut; return kickDegrees * (1f - x * x * (3f - 2f * x)); } // smooth ease back
        return 0f;
    }

    // Cinemachine calls this after each stage of moving the camera. We add our offsets at the very end,
    // after CameraCollision and the aim have done their work.
    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize) return;

        float shake = CurrentShake() * shakeStrength;
        if (shake > 0f)
        {
            // Smooth random wobble (Perlin noise), in the camera's own right/up directions.
            float time = Time.time * shakeFrequency;
            float x = Mathf.PerlinNoise(time, 0.37f) * 2f - 1f;
            float y = Mathf.PerlinNoise(0.71f, time) * 2f - 1f;
            Quaternion look = state.GetFinalOrientation();
            state.PositionCorrection += look * new Vector3(x, y, 0f) * shake;
            state.OrientationCorrection *= Quaternion.Euler(-y * shake * shakeTiltDegrees, x * shake * shakeTiltDegrees, 0f);
        }

        Vector3 jolt = CurrentJolt() * shakeStrength;
        if (jolt != Vector3.zero) state.PositionCorrection += jolt;

        float kick = CurrentKick() * fovKickStrength;
        if (kick != 0f)
        {
            LensSettings lens = state.Lens;
            lens.FieldOfView = Mathf.Clamp(lens.FieldOfView + kick, 1f, 179f);
            state.Lens = lens;
        }
    }
}
