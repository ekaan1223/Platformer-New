using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// PLAYER MOVE CLIP BUILDER
// Makes the animation clips for the player's double jump, dash (ground and air) and dash stop, from Caleb's own
// clips, and puts them on the DoubleJump, Dash, Air Dash and Dash Stop states of CalebPlayer.controller (Air Dash
// and Dash Stop are created if missing).
//
//   Tools > Player > Rebuild Double Jump and Dash Clips
//
// How it works: a hidden copy of Caleb is posed (starting from a frame of an existing clip, then bending bones in the
// directions written below), the pose is read back as humanoid muscle values, and those are keyed into an .anim file.
// Because the poses start from Caleb's own Jumping / Fast Run / falling idle clips, the new clips keep the same style,
// the same weapon grip and blend smoothly with the states around them.
//
// To change a move: edit the numbers in BuildDoubleJump / BuildDash and run the menu item again. The clips are
// overwritten in place, so the Animator keeps pointing at them.
//
// Directions below are in the character's own space: +Z = forward, +Y = up, +X = the character's right.
public static class PlayerMoveClipBuilder
{
    const string PlayerPrefabPath = "Assets/Prefabs Player/Player.prefab";
    const string ControllerPath = "Assets/CalebPlayer.controller";
    const string OutputFolder = "Assets/Animation/Player";
    const string DoubleJumpClipPath = OutputFolder + "/Caleb Double Jump Flip.anim";
    const string DashClipPath = OutputFolder + "/Caleb Dash.anim";
    const string DashStopClipPath = OutputFolder + "/Caleb Dash Stop.anim";
    const string AirDashClipPath = OutputFolder + "/Caleb Air Dash.anim";
    const string IdleSourcePath = "Assets/NEWCHARS/Denenecek animasyonlar/Idle.fbx";
    const string JumpSourcePath = "Assets/NEWCHARS/Denenecek animasyonlar/Jumping.fbx";
    const string FallSourcePath = "Assets/NEWCHARS/Denenecek animasyonlar/falling idle.fbx";
    const string RunSourcePath = "Assets/NEWCHARS/Denenecek animasyonlar/Fast Run.fbx";
    const float SampleRate = 60f;

    [MenuItem("Tools/Player/Rebuild Double Jump and Dash Clips")]
    public static void Build()
    {
        using (var rig = new Rig(PlayerPrefabPath))
        {
            AnimationClip doubleJump = SaveClip(DoubleJumpClipPath, BuildDoubleJump(rig));
            AnimationClip dash = SaveClip(DashClipPath, BuildDash(rig));
            AnimationClip airDash = SaveClip(AirDashClipPath, BuildAirDash(rig));
            AnimationClip dashStop = SaveClip(DashStopClipPath, BuildDashStop(rig));
            WireController(doubleJump, dash, airDash, dashStop);

            // Save only what this tool changed (SaveAssets would also write any other unsaved asset in the project).
            AssetDatabase.SaveAssetIfDirty(doubleJump);
            AssetDatabase.SaveAssetIfDirty(dash);
            AssetDatabase.SaveAssetIfDirty(airDash);
            AssetDatabase.SaveAssetIfDirty(dashStop);
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath));
        }
        Debug.Log("Player double jump and dash clips rebuilt: " + DoubleJumpClipPath + ", " + DashClipPath);
    }

    // =====================================================================================
    // DOUBLE JUMP: a quick front flip. Tuck in, spin once forward, open up into the falling pose.
    // The double jump rises for about 0.35 s before the Animator moves on to Falling, so the spin fits inside that.
    // =====================================================================================
    static List<HumanPose> BuildDoubleJump(Rig rig)
    {
        const float length = 0.42f;      // whole clip (seconds)
        const float tuckDone = 0.08f;    // fully tucked at this time
        const float openStart = 0.30f;   // start opening up at this time
        const float spinStart = 0.02f;   // the spin starts...
        const float spinEnd = 0.36f;     // ...and finishes here (one full turn)

        // Start: Caleb's own jump, at the moment the feet have left the ground.
        HumanPose air = rig.PoseFrom(LoadClip(JumpSourcePath), 0.6f, null);

        // Tucked: knees pulled to the chest, back rounded, arms hugging the shins (the weapon stays in the right hand).
        HumanPose tuck = rig.PoseFrom(LoadClip(JumpSourcePath), 0.6f, r =>
        {
            r.Bend(HumanBodyBones.Spine, 18f);
            r.Bend(HumanBodyBones.Chest, 14f);
            r.Bend(HumanBodyBones.UpperChest, 8f);
            r.Bend(HumanBodyBones.Neck, 10f);
            r.Aim(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, new Vector3(-0.15f, 0.55f, 1f));
            r.Aim(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, new Vector3(0.15f, 0.55f, 1f));
            r.Aim(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, new Vector3(-0.05f, -1f, -0.45f));
            r.Aim(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, new Vector3(0.05f, -1f, -0.45f));
            r.Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, new Vector3(-0.35f, -0.45f, 0.8f));
            r.Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, new Vector3(0.35f, -0.45f, 0.8f));
            r.Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, new Vector3(0.25f, -0.6f, 0.75f));
            r.Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, new Vector3(-0.25f, -0.6f, 0.75f));
        });

        // End: the pose the Falling state starts with, so the hand-off is seamless.
        HumanPose open = rig.PoseFrom(LoadClip(FallSourcePath), 0f, null);
        open.bodyPosition = air.bodyPosition; // keep the body where the flip spun it

        var frames = new List<HumanPose>();
        int count = Mathf.RoundToInt(length * SampleRate) + 1;
        for (int i = 0; i < count; i++)
        {
            float t = i / SampleRate;
            HumanPose pose;
            if (t <= tuckDone) pose = Lerp(air, tuck, Smooth(t / tuckDone));
            else if (t < openStart) pose = Copy(tuck);
            else pose = Lerp(tuck, open, Smooth((t - openStart) / (length - openStart)));

            float spin = 360f * Smooth(Mathf.InverseLerp(spinStart, spinEnd, t));
            pose.bodyRotation = Quaternion.AngleAxis(spin, Vector3.right) * pose.bodyRotation; // + around the right axis = head goes forward
            frames.Add(pose);
        }
        return frames;
    }

    // =====================================================================================
    // DASH: a low lunge glide (matches the reference images the team picked).
    //   - torso pitched far forward (~65Â°), back straight, head lifted to look ahead
    //   - front (left) leg: knee deeply bent, thigh reaching forward, foot planted under the knee
    //   - back (right) leg: stretched straight out behind, on the toes
    //   - both arms swept back along the body, hands down by the hips/thighs (the weapon trails behind)
    // He drops into it in a flash and holds it while the dash carries him; the Animator leaves it when the dash
    // ends. In the air ("Air Dash") it's the same body with the front knee tucked up instead of planted.
    // The ground landing is a separate clip: DASH STOP.
    // =====================================================================================
    const float DashWindupSeconds = 0f;   // keep equal to PlayerController.dashWindupSeconds (0 = the dash starts at once)
    const float DropSeconds = 0.08f;      // how fast he drops into the lunge
    const float LungeLean = 74f;          // torso angle forward from upright (degrees)

    // The lunge pose. Leg and weapon directions are written as seen from the side in the game (+Z forward, +Y up)
    // and corrected for the lean; the arms are written along the body (they hang back along the leaned torso).
    static HumanPose Lunge(Rig rig, AnimationClip source, float sourceTime, float lean, bool inAir)
    {
        Vector3 W(float x, float y, float z) => Quaternion.AngleAxis(-lean, Vector3.right) * new Vector3(x, y, z);
        HumanPose pose = rig.PoseFrom(source, sourceTime, r =>
        {
            r.Bend(HumanBodyBones.Spine, 3f);
            r.Bend(HumanBodyBones.Chest, 3f);
            r.Bend(HumanBodyBones.Neck, -lean * 0.32f);  // lift the head so he looks ahead, not at the floor
            r.Bend(HumanBodyBones.Head, -lean * 0.38f);

            // Arms swept back: straight down along the (leaned) body, a little behind it, hands by the hips.
            r.Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, new Vector3(-0.2f, -1f, -0.3f));
            r.Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, new Vector3(-0.08f, -1f, -0.15f));
            r.Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, new Vector3(0.2f, -1f, -0.3f));
            r.Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, new Vector3(0.08f, -1f, -0.15f));
            r.AimHeldItem(HumanBodyBones.RightHand, "Weapon", Vector3.down, W(0.15f, -0.1f, -1f)); // weapon trailing behind

            if (!inAir)
            {
                // Front leg: thigh forward and down, knee deeply bent, shin down to the planted foot.
                r.Aim(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, W(-0.08f, -0.42f, 0.9f));
                r.Aim(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, W(-0.02f, -0.95f, -0.3f));
                // Back leg: long and straight behind.
                r.Aim(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, W(0.1f, -0.4f, -0.91f));
                r.Aim(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, W(0.05f, -0.33f, -0.94f));
            }
            else
            {
                // Front knee tucked up under the body, back leg trailing.
                r.Aim(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, W(-0.08f, -0.35f, 0.93f));
                r.Aim(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, W(-0.02f, -0.8f, -0.6f));
                r.Aim(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, W(0.1f, -0.3f, -0.95f));
                r.Aim(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, W(0.04f, -0.2f, -0.98f));
            }
        });
        pose.bodyRotation = Quaternion.AngleAxis(lean, Vector3.right) * pose.bodyRotation;
        if (!inAir) rig.PutFeetOnGround(ref pose);
        return pose;
    }

    static List<HumanPose> BuildDash(Rig rig)
    {
        const float length = 0.45f; // longer than any dash; the lunge is held to the end
        AnimationClip idle = LoadClip(IdleSourcePath);
        HumanPose entry = Lunge(rig, idle, 0f, LungeLean * 0.45f, false); // half-way down: where the drop starts
        HumanPose low = Lunge(rig, idle, 0f, LungeLean, false);
        HumanPose lowEnd = Lunge(rig, idle, 0f, LungeLean - 4f, false);   // eases up a hair while gliding
        return DropAndHold(entry, low, lowEnd, length);
    }

    static List<HumanPose> BuildAirDash(Rig rig)
    {
        const float length = 0.45f;
        AnimationClip fall = LoadClip(FallSourcePath);
        HumanPose entry = rig.PoseFrom(fall, 0f, null);
        HumanPose low = Lunge(rig, fall, 0f, LungeLean - 5f, true);
        HumanPose lowEnd = Lunge(rig, fall, 0f, LungeLean - 10f, true);
        low.bodyPosition = entry.bodyPosition; // keep the body at the falling pose's height: no ground to put the feet on
        lowEnd.bodyPosition = entry.bodyPosition;
        return DropAndHold(entry, low, lowEnd, length);
    }

    // Snap from 'entry' into 'low' in DropSeconds (fast start, soft finish), then drift to 'lowEnd' to the end.
    static List<HumanPose> DropAndHold(HumanPose entry, HumanPose low, HumanPose lowEnd, float length)
    {
        var frames = new List<HumanPose>();
        int count = Mathf.RoundToInt(length * SampleRate) + 1;
        for (int i = 0; i < count; i++)
        {
            float t = i / SampleRate;
            if (t <= DropSeconds) frames.Add(Lerp(entry, low, EaseOut(t / DropSeconds)));
            else frames.Add(Lerp(low, lowEnd, Smooth((t - DropSeconds) / (length - DropSeconds))));
        }
        return frames;
    }

    static float EaseOut(float x)
    {
        x = Mathf.Clamp01(x);
        return 1f - (1f - x) * (1f - x) * (1f - x);
    }

    // =====================================================================================
    // DASH STOP: the landing after a dash on the ground. From the low lunge he pushes up off the front leg, rocks
    // back a touch past upright, and settles into the idle stance.
    // =====================================================================================
    static List<HumanPose> BuildDashStop(Rig rig)
    {
        const float length = 0.36f;
        AnimationClip idle = LoadClip(IdleSourcePath);

        HumanPose Rising(float lean, float knees)
        {
            Vector3 W(float x, float y, float z) => Quaternion.AngleAxis(-lean, Vector3.right) * new Vector3(x, y, z);
            HumanPose pose = rig.PoseFrom(idle, 0f, r =>
            {
                r.Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, new Vector3(-0.2f, -1f, -0.2f * knees));
                r.Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, new Vector3(0.2f, -1f, -0.2f * knees));
                if (knees <= 0f) return;
                r.Aim(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, W(-0.1f, -1f, 0.7f * knees));
                r.Aim(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, W(-0.03f, -1f, -0.25f * knees));
                r.Aim(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, W(0.1f, -1f, -0.45f * knees));
                r.Aim(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, W(0.04f, -1f, -0.4f * knees));
            });
            pose.bodyRotation = Quaternion.AngleAxis(lean, Vector3.right) * pose.bodyRotation;
            rig.PutFeetOnGround(ref pose);
            return pose;
        }

        var beats = new List<(float time, HumanPose pose)>
        {
            (0.00f, Lunge(rig, idle, 0f, LungeLean - 4f, false)), // where the dash left him
            (0.10f, Rising(lean: 30f, knees: 0.8f)),              // pushing up off the front leg
            (0.20f, Rising(lean: -3f, knees: 0.2f)),              // a touch past upright
            (0.30f, Rising(lean: 0f, knees: 0f)),                 // standing (close to the Idle state's first frame)
        };
        HumanPose rest = rig.PoseFrom(idle, 0f, null);
        rig.PutFeetOnGround(ref rest);
        beats[beats.Count - 1] = (0.30f, rest);

        var frames = new List<HumanPose>();
        int count = Mathf.RoundToInt(length * SampleRate) + 1;
        for (int i = 0; i < count; i++)
        {
            float t = i / SampleRate;
            int b = 0;
            while (b < beats.Count - 2 && t >= beats[b + 1].time) b++;
            float x = Mathf.InverseLerp(beats[b].time, beats[b + 1].time, t);
            frames.Add(Lerp(beats[b].pose, beats[b + 1].pose, Smooth(x)));
        }
        return frames;
    }

    // =====================================================================================
    // ANIMATOR: put the clips on their states and let the flip finish before Falling takes over.
    // =====================================================================================
    static void WireController(AnimationClip doubleJump, AnimationClip dash, AnimationClip airDash, AnimationClip dashStop)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) { Debug.LogError("PlayerMoveClipBuilder: " + ControllerPath + " not found."); return; }
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        AnimatorState doubleJumpState = FindState(machine, "DoubleJump");
        AnimatorState dashState = FindState(machine, "Dash");
        if (doubleJumpState == null || dashState == null) { Debug.LogError("PlayerMoveClipBuilder: DoubleJump or Dash state missing."); return; }
        AnimatorState airDashState = FindOrAddState(machine, "Air Dash", dashState, new Vector3(0f, -70f, 0f));

        Undo.RecordObjects(new Object[] { doubleJumpState, dashState, airDashState }, "Wire double jump and dash clips");
        doubleJumpState.motion = doubleJump;
        doubleJumpState.speed = 1f;
        dashState.motion = dash;
        dashState.speed = 1f;
        airDashState.motion = airDash;
        airDashState.speed = 1f;

        foreach (AnimatorStateTransition transition in doubleJumpState.transitions)
        {
            if (transition.destinationState == null || transition.destinationState.name != "Falling") continue;
            Undo.RecordObject(transition, "Let the flip finish");
            transition.hasExitTime = true;  // wait until the flip has (almost) landed its turn...
            transition.exitTime = 0.85f;    // ...then hand over to Falling once we are also falling
            transition.duration = 0.12f;
        }
        WireDashes(machine, dashState, airDashState, dashStop);
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
        {
            if (transition.destinationState != doubleJumpState) continue;
            Undo.RecordObject(transition, "Snappy double jump");
            transition.duration = 0.06f;
            transition.offset = 0f; // start at the first frame, or the tuck and part of the spin are skipped
            transition.canTransitionToSelf = true; // a third air jump (maxAirJumps > 1) flips again
        }
        EditorUtility.SetDirty(controller);
    }

    // The dash states:
    //   Any State -> Dash       Dashing and on the ground (running shoulder charge)
    //   Any State -> Air Dash   Dashing and in the air (flying shoulder charge)
    //   Dash / Air Dash -> Dash Stop   when the dash is over on the ground
    //   Dash / Air Dash -> Falling     when the dash is over in the air
    //   Dash Stop -> Idle       when the clip has played
    //   Dash Stop -> Walk       when moving, once the lead foot has planted and he has rocked back up
    //   Dash Stop -> Falling    when walking off a ledge during it
    // Jump, attack, another dash etc. still interrupt them through their Any State transitions.
    static void WireDashes(AnimatorStateMachine machine, AnimatorState dashState, AnimatorState airDashState, AnimationClip stopClip)
    {
        AnimatorState idle = FindState(machine, "Idle");
        AnimatorState walk = FindState(machine, "Walk");
        AnimatorState falling = FindState(machine, "Falling");
        if (idle == null || walk == null || falling == null) { Debug.LogError("PlayerMoveClipBuilder: Idle, Walk or Falling state missing."); return; }

        AnimatorState stop = FindOrAddState(machine, "Dash Stop", dashState, new Vector3(0f, 70f, 0f));
        Undo.RecordObject(stop, "Wire Dash Stop");
        stop.motion = stopClip;
        stop.speed = 1f;

        // Any State -> Dash only on the ground, Any State -> Air Dash only in the air.
        AnimatorStateTransition toAir = null;
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
        {
            if (transition.destinationState == airDashState) toAir = transition;
            if (transition.destinationState != dashState) continue;
            Undo.RecordObject(transition, "Ground dash only on the ground");
            SetConditions(transition, (AnimatorConditionMode.If, 0f, "Dashing"), (AnimatorConditionMode.If, 0f, "Grounded"));
        }
        if (toAir == null) toAir = machine.AddAnyStateTransition(airDashState);
        Undo.RecordObject(toAir, "Air dash in the air");
        toAir.duration = 0.05f;
        toAir.offset = 0f;
        toAir.hasExitTime = false;
        toAir.canTransitionToSelf = false;
        SetConditions(toAir, (AnimatorConditionMode.If, 0f, "Dashing"), (AnimatorConditionMode.IfNot, 0f, "Grounded"));

        foreach (AnimatorState state in new[] { dashState, airDashState })
        {
            foreach (AnimatorStateTransition old in state.transitions) state.RemoveTransition(old);
            AnimatorStateTransition land = state.AddTransition(stop);
            land.hasExitTime = false;
            land.duration = 0.08f;
            SetConditions(land, (AnimatorConditionMode.IfNot, 0f, "Dashing"), (AnimatorConditionMode.If, 0f, "Grounded"));
            AnimatorStateTransition air = state.AddTransition(falling);
            air.hasExitTime = false;
            air.duration = 0.15f;
            SetConditions(air, (AnimatorConditionMode.IfNot, 0f, "Dashing"), (AnimatorConditionMode.IfNot, 0f, "Grounded"));
        }

        foreach (AnimatorStateTransition old in stop.transitions) stop.RemoveTransition(old);
        AnimatorStateTransition toIdle = stop.AddTransition(idle);
        toIdle.hasExitTime = true;
        toIdle.exitTime = 0.8f;
        toIdle.duration = 0.1f;

        AnimatorStateTransition toWalk = stop.AddTransition(walk);
        toWalk.hasExitTime = true;
        toWalk.exitTime = 0.15f; // 0.05 s in: just the foot plant, then movement takes over (feels responsive)
        toWalk.duration = 0.12f;
        toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        AnimatorStateTransition toFalling = stop.AddTransition(falling);
        toFalling.hasExitTime = false;
        toFalling.duration = 0.15f;
        SetConditions(toFalling, (AnimatorConditionMode.IfNot, 0f, "Grounded"), (AnimatorConditionMode.Less, -2f, "VerticalSpeed"));
    }

    static void SetConditions(AnimatorStateTransition transition, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions)
    {
        var list = new AnimatorCondition[conditions.Length];
        for (int i = 0; i < conditions.Length; i++)
            list[i] = new AnimatorCondition { mode = conditions[i].mode, threshold = conditions[i].threshold, parameter = conditions[i].parameter };
        transition.conditions = list;
    }

    static AnimatorState FindOrAddState(AnimatorStateMachine machine, string name, AnimatorState near, Vector3 offset)
    {
        AnimatorState state = FindState(machine, name);
        if (state != null) return state;
        Vector3 position = Vector3.zero;
        foreach (ChildAnimatorState child in machine.states) if (child.state == near) position = child.position;
        return machine.AddState(name, position + offset);
    }
    static AnimatorState FindState(AnimatorStateMachine machine, string name)
    {
        foreach (ChildAnimatorState child in machine.states) if (child.state.name == name) return child.state;
        return null;
    }

    // =====================================================================================
    // CLIP WRITING
    // =====================================================================================
    static AnimationClip SaveClip(string path, List<HumanPose> frames, bool stepped = false)
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Animation", "Player");

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip();
        else clip.ClearCurves();
        clip.frameRate = SampleRate;

        // Quaternions q and -q are the same rotation; keep neighbours on the same side so the curves don't jump.
        for (int i = 1; i < frames.Count; i++)
        {
            if (Quaternion.Dot(frames[i - 1].bodyRotation, frames[i].bodyRotation) >= 0f) continue;
            HumanPose p = frames[i];
            Quaternion q = p.bodyRotation;
            p.bodyRotation = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            frames[i] = p;
        }

        var bindings = new List<EditorCurveBinding>();
        var curves = new List<AnimationCurve>();
        void Add(string property, System.Func<HumanPose, float> value)
        {
            bindings.Add(EditorCurveBinding.FloatCurve("", typeof(Animator), property));
            curves.Add(MakeCurve(frames, value, stepped));
        }

        Add("RootT.x", p => p.bodyPosition.x);
        Add("RootT.y", p => p.bodyPosition.y);
        Add("RootT.z", p => p.bodyPosition.z);
        Add("RootQ.x", p => p.bodyRotation.x);
        Add("RootQ.y", p => p.bodyRotation.y);
        Add("RootQ.z", p => p.bodyRotation.z);
        Add("RootQ.w", p => p.bodyRotation.w);
        for (int m = 0; m < HumanTrait.MuscleCount; m++)
        {
            int index = m;
            Add(MuscleCurveName(HumanTrait.MuscleName[m]), p => p.muscles[index]);
        }
        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());

        // Bake all root movement into the pose: the PlayerController moves the player, the clip only poses the body.
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        settings.loopBlendOrientation = true;
        settings.loopBlendPositionY = true;
        settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = true;
        settings.keepOriginalPositionY = true;
        settings.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew) AssetDatabase.CreateAsset(clip, path);
        else EditorUtility.SetDirty(clip);
        return clip;
    }

    // Keys every frame, with tangents through the neighbours so the motion is smooth between keys.
    // 'stepped' (stop-motion): flat tangents, so held poses stay perfectly still and the next pose snaps in.
    static AnimationCurve MakeCurve(List<HumanPose> frames, System.Func<HumanPose, float> value, bool stepped)
    {
        var keys = new Keyframe[frames.Count];
        for (int i = 0; i < frames.Count; i++) keys[i] = new Keyframe(i / SampleRate, value(frames[i]));
        for (int i = 0; i < keys.Length; i++)
        {
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(keys.Length - 1, i + 1);
            float slope = stepped || b == a ? 0f : (keys[b].value - keys[a].value) / (keys[b].time - keys[a].time);
            keys[i].inTangent = slope;
            keys[i].outTangent = slope;
        }
        return new AnimationCurve(keys);
    }

    // Finger muscles are named differently in clips than in HumanTrait.MuscleName:
    // "Left Index 1 Stretched" -> "LeftHand.Index.1 Stretched", "Left Index Spread" -> "LeftHand.Index.Spread".
    static string MuscleCurveName(string muscle)
    {
        string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
        foreach (string finger in fingers)
        {
            foreach (string side in new[] { "Left", "Right" })
            {
                string prefix = side + " " + finger + " ";
                if (!muscle.StartsWith(prefix)) continue;
                string rest = muscle.Substring(prefix.Length); // "1 Stretched" or "Spread"
                return side + "Hand." + finger + "." + rest;
            }
        }
        return muscle;
    }

    static AnimationClip LoadClip(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview")) return clip;
        throw new System.Exception("PlayerMoveClipBuilder: no clip in " + path);
    }

    static void SetMuscle(ref HumanPose pose, string muscle, float value)
    {
        int index = System.Array.IndexOf(HumanTrait.MuscleName, muscle);
        if (index < 0) throw new System.Exception("PlayerMoveClipBuilder: unknown muscle " + muscle);
        pose.muscles[index] = value;
    }

    static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    static HumanPose Copy(HumanPose p)
    {
        return new HumanPose { bodyPosition = p.bodyPosition, bodyRotation = p.bodyRotation, muscles = (float[])p.muscles.Clone() };
    }

    static HumanPose Lerp(HumanPose a, HumanPose b, float t)
    {
        var result = new HumanPose
        {
            bodyPosition = Vector3.Lerp(a.bodyPosition, b.bodyPosition, t),
            bodyRotation = Quaternion.Slerp(a.bodyRotation, b.bodyRotation, t),
            muscles = new float[a.muscles.Length]
        };
        for (int i = 0; i < result.muscles.Length; i++) result.muscles[i] = Mathf.Lerp(a.muscles[i], b.muscles[i], t);
        return result;
    }

    // =====================================================================================
    // RIG: a hidden copy of Caleb at the origin, used to turn bone directions into muscle values.
    // =====================================================================================
    sealed class Rig : System.IDisposable
    {
        readonly GameObject model;
        readonly Animator animator;
        readonly HumanPoseHandler handler;

        public Rig(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Animator source = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
            if (source == null || source.avatar == null || !source.avatar.isHuman)
                throw new System.Exception("PlayerMoveClipBuilder: no humanoid Animator found in " + prefabPath);

            model = Object.Instantiate(source.gameObject);
            model.hideFlags = HideFlags.HideAndDontSave;
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            handler = new HumanPoseHandler(animator.avatar, model.transform);
        }

        public void Dispose()
        {
            handler.Dispose();
            Object.DestroyImmediate(model);
        }

        // Takes one frame of a clip, stands the body straight up facing forward, lets 'edit' bend bones, and
        // returns the result. The body rotation in the result is that upright one; callers add lean / spin on top.
        public HumanPose PoseFrom(AnimationClip clip, float time, System.Action<Rig> edit)
        {
            clip.SampleAnimation(model, time);
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            pose.bodyRotation = Quaternion.identity;
            pose.bodyPosition = new Vector3(0f, pose.bodyPosition.y, 0f);
            handler.SetHumanPose(ref pose);

            if (edit != null)
            {
                edit(this);
                Vector3 keepPosition = pose.bodyPosition;
                handler.GetHumanPose(ref pose);
                pose.bodyRotation = Quaternion.identity; // bending limbs nudges the measured body a little; keep it upright
                pose.bodyPosition = keepPosition;
            }
            return pose;
        }

        // Bends a bone forward around the character's right axis (negative = backward / head up).
        public void Bend(HumanBodyBones bone, float degrees)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t == null) return; // optional bones (UpperChest, Neck) may not exist on every rig
            t.rotation = Quaternion.AngleAxis(degrees, Vector3.right) * t.rotation;
        }

        // Turns a bone left / right around the up axis (positive = toward the character's right).
        public void Turn(HumanBodyBones bone, float degrees)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t == null) return;
            t.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * t.rotation;
        }

        // Turns a bone so it points from itself toward 'child' along the given direction.
        public void Aim(HumanBodyBones bone, HumanBodyBones child, Vector3 direction)
        {
            Transform a = animator.GetBoneTransform(bone);
            Transform b = animator.GetBoneTransform(child);
            if (a == null || b == null) return;
            Vector3 current = b.position - a.position;
            if (current.sqrMagnitude < 1e-8f) return;
            a.rotation = Quaternion.FromToRotation(current, direction.normalized) * a.rotation;
        }

        // Turns a hand so an object it holds (a child called 'itemName', e.g. the weapon) points along 'direction'.
        // 'itemAxis' is the item's long axis in its own space. The wrist's limits may stop it a little short.
        public void AimHeldItem(HumanBodyBones hand, string itemName, Vector3 itemAxis, Vector3 direction)
        {
            Transform handBone = animator.GetBoneTransform(hand);
            Transform item = handBone != null ? handBone.Find(itemName) : null;
            if (item == null) return; // no weapon on this rig: nothing to aim
            Vector3 current = item.TransformDirection(itemAxis);
            handBone.rotation = Quaternion.FromToRotation(current, direction.normalized) * handBone.rotation;
        }

        // Which way a held item (see AimHeldItem) points right now. Vector3.forward if there is no such item.
        public Vector3 HeldItemDirection(HumanBodyBones hand, string itemName, Vector3 itemAxis)
        {
            Transform handBone = animator.GetBoneTransform(hand);
            Transform item = handBone != null ? handBone.Find(itemName) : null;
            return item != null ? item.TransformDirection(itemAxis).normalized : Vector3.forward;
        }

        // How many meters one unit of a pose's body position is, for this character.
        public float MetersPerUnit => animator.humanScale * model.transform.lossyScale.y;

        // Moves the body up or down so the lowest point of the feet touches y = 0.
        public void PutFeetOnGround(ref HumanPose pose)
        {
            handler.SetHumanPose(ref pose);
            float metersPerUnit = animator.humanScale * model.transform.lossyScale.y;
            float lowest = float.PositiveInfinity;
            foreach (var side in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes) })
            {
                Transform foot = animator.GetBoneTransform(side.Item1);
                Transform toes = animator.GetBoneTransform(side.Item2);
                // The ankle sits about a heel's height above the sole; the toe joint sits on the sole.
                if (foot != null) lowest = Mathf.Min(lowest, foot.position.y - 0.16f);
                if (toes != null) lowest = Mathf.Min(lowest, toes.position.y);
            }
            if (float.IsInfinity(lowest)) return;
            pose.bodyPosition.y -= lowest / metersPerUnit;
        }
    }
}
