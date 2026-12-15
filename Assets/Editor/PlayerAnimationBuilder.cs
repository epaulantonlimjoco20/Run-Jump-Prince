using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds the player's Animator Controller and animation clips directly from the
/// 12 character frames, using the grouping the artwork was drawn in:
///
///   fighter_00 .. fighter_03   idle  (4 frames)
///   fighter_04 .. fighter_07   jump  (4 frames)
///   fighter_08 .. fighter_11   run   (4 frames)
///
/// The jump frames are reused, at a faster rate, for the falling pose, because the
/// artwork has no separate set of falling frames.
///
/// Re-run "Tools > Platformer > 3 - Build Animations" after swapping the art and
/// every clip is regenerated against the new frames.
/// </summary>
public static class PlayerAnimationBuilder
{
    public const string ControllerPath =
        ProjectSettingsSetup.AnimationsFolder + "/Player/PlayerAnimator.controller";

    public const string IdleState = "Idle";
    public const string RunState = "Run";
    public const string JumpState = "Jump";
    public const string FallState = "Fall";

    /// <summary>The four frames the artwork provides for each action.</summary>
    private static readonly int[] IdleFrames = { 0, 1, 2, 3 };
    private static readonly int[] JumpFrames = { 4, 5, 6, 7 };
    private static readonly int[] RunFrames = { 8, 9, 10, 11 };

    private const string SpeedParameter = "Speed";
    private const string GroundedParameter = "Grounded";
    private const string VerticalParameter = "VerticalVelocity";

    [MenuItem("Tools/Platformer/3 - Build Animations")]
    public static void BuildFromMenu()
    {
        ReimportFrames();
        Build();
    }

    /// <summary>
    /// Forces the twelve character frames to be re-read from disk.
    ///
    /// Dropping new artwork into Assets/Art/Player does not always get picked up.
    /// If the replacement files carry an older timestamp than their .meta files -
    /// which happens whenever they are copied out of a zip, a download, or a
    /// version control checkout - the import pipeline decides nothing changed and
    /// keeps serving the old cached sprites. The game then shows the previous
    /// artwork no matter how many times it is rebuilt.
    ///
    /// Forcing the update removes that whole class of confusion: swap the files,
    /// press the button, and the new frames are definitely in.
    /// </summary>
    [MenuItem("Tools/Platformer/0 - Reimport Character Art")]
    public static void ReimportFrames()
    {
        AssetDatabase.Refresh();

        for (int i = 0; i < 12; i++)
        {
            string path = $"{ProjectSettingsSetup.PlayerArtFolder}/fighter_{i:00}.png";
            if (!File.Exists(path)) continue;

            AssetDatabase.ImportAsset(path,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

            // Touch the file so its timestamp is newer than the .meta as well, so
            // the next editor launch agrees with what we just imported.
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }

        AssetDatabase.Refresh();
        Debug.Log("[Animations] Character frames reimported from Assets/Art/Player.");
    }

    public static AnimatorController Build()
    {
        List<Sprite> frames = LoadFrames();
        if (frames.Count < 12)
        {
            Debug.LogError($"[Animations] Expected 12 character frames, found {frames.Count}. "
                           + "Put the artwork in Assets/Art/Player named fighter_00 .. fighter_11.");
            return null;
        }

        AnimatorController controller = GetOrCreateController();

        // Clips ------------------------------------------------------------
        AnimationClip idle = CreateClip("Player_Idle", IdleFrames, frames, 6f, true);
        AnimationClip run = CreateClip("Player_Run", RunFrames, frames, 12f, true);
        AnimationClip jump = CreateClip("Player_Jump", JumpFrames, frames, 9f, false);
        AnimationClip fall = CreateClip("Player_Fall", JumpFrames, frames, 16f, true);

        // Machine ---------------------------------------------------------
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        AnimatorState idleState = machine.AddState(IdleState, new Vector3(260f, 60f));
        AnimatorState runState = machine.AddState(RunState, new Vector3(260f, -60f));
        AnimatorState jumpState = machine.AddState(JumpState, new Vector3(520f, 140f));
        AnimatorState fallState = machine.AddState(FallState, new Vector3(520f, -40f));

        idleState.motion = idle;
        runState.motion = run;
        jumpState.motion = jump;
        fallState.motion = fall;

        foreach (AnimatorState state in new[] { idleState, runState, jumpState, fallState })
        {
            state.writeDefaultValues = true;
        }

        // Grounded <-> running --------------------------------------------
        Link(idleState, runState, new[] { Greater(SpeedParameter, 0.12f) }, 0.08f, 0f);
        Link(runState, idleState, new[] { Less(SpeedParameter, 0.12f) }, 0.12f, 0f);

        // Airborne ---------------------------------------------------------
        AnimatorCondition[] rising = { Not(GroundedParameter), Greater(VerticalParameter, 0.5f) };
        AnimatorCondition[] descending = { Not(GroundedParameter), Less(VerticalParameter, 0.5f) };
        AnimatorCondition[] landed = { Grounded() };

        AnyState(machine, jumpState, rising, 0.04f);
        AnyState(machine, fallState, descending, 0.06f);

        Link(jumpState, fallState, new[] { Less(VerticalParameter, 0.5f) }, 0.05f, 0.1f);
        Link(jumpState, idleState, landed, 0.08f, 0f);
        Link(fallState, idleState, landed, 0.08f, 0f);
        Link(fallState, runState, new[] { Greater(SpeedParameter, 0.12f) }, 0.08f, 0f);

        machine.defaultState = idleState;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[Animations] Player Animator Controller rebuilt - "
                  + $"idle [{string.Join(",", IdleFrames)}], "
                  + $"jump [{string.Join(",", JumpFrames)}], "
                  + $"run [{string.Join(",", RunFrames)}].");
        return controller;
    }

    // ------------------------------------------------------------------
    private static AnimatorStateTransition Link(AnimatorState from, AnimatorState to,
                                                AnimatorCondition[] conditions,
                                                float duration, float fixedTimeOffset)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = fixedTimeOffset > 0f;
        transition.exitTime = fixedTimeOffset;
        transition.duration = duration;
        transition.canTransitionToSelf = false;
        for (int i = 0; i < conditions.Length; i++)
        {
            transition.AddCondition(conditions[i].mode, conditions[i].threshold,
                                    conditions[i].parameter);
        }
        return transition;
    }

    private static void AnyState(AnimatorStateMachine machine, AnimatorState to,
                                 AnimatorCondition[] conditions, float duration)
    {
        AnimatorStateTransition transition = machine.AddAnyStateTransition(to);
        transition.hasExitTime = false;
        transition.duration = duration;
        transition.canTransitionToSelf = false;
        for (int i = 0; i < conditions.Length; i++)
        {
            transition.AddCondition(conditions[i].mode, conditions[i].threshold,
                                    conditions[i].parameter);
        }
    }

    private static AnimatorController GetOrCreateController()
    {
        // Always rebuild from scratch. Reusing the controller would pile up a
        // duplicate set of states on every run, and the duplicated states end up
        // with no motion assigned - which is why the character would stand there
        // on a single frame forever.
        AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter(SpeedParameter, AnimatorControllerParameterType.Float);
        controller.AddParameter(GroundedParameter, AnimatorControllerParameterType.Bool);
        controller.AddParameter(VerticalParameter, AnimatorControllerParameterType.Float);
        return controller;
    }

    private static List<Sprite> LoadFrames()
    {
        List<Sprite> frames = new List<Sprite>();
        for (int i = 0; i < 12; i++)
        {
            Sprite sprite = ProjectSettingsSetup.LoadSprite(
                ProjectSettingsSetup.PlayerArtFolder, "fighter_" + i.ToString("00"));
            if (sprite == null)
            {
                Debug.LogError($"[Animations] Missing frame fighter_{i:00}.png");
                return frames;
            }
            frames.Add(sprite);
        }
        return frames;
    }

    public static AnimationClip CreateClip(string name, int[] frameIndices, List<Sprite> frames,
                                            float frameRate, bool loop)
    {
        string path = $"{ProjectSettingsSetup.AnimationsFolder}/Player/{name}.anim";

        // The clip has to exist as an asset before anything references it, so a
        // stale version is cleared and the clip saved first.
        AssetDatabase.DeleteAsset(path);

        AnimationClip clip = new AnimationClip
        {
            name = name,
            frameRate = frameRate,
            wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever
        };

        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frameIndices.Length];
        for (int i = 0; i < frameIndices.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe
            {
                time = i / frameRate,
                value = frames[frameIndices[i]]
            };
        }

        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(
            "", typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AssetDatabase.CreateAsset(clip, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        // Re-load so the state machine references the saved asset rather than a
        // transient in-memory object.
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }

    // ------------------------------------------------------------------
    private static AnimatorCondition Greater(string parameter, float value) =>
        new AnimatorCondition { mode = AnimatorConditionMode.Greater, parameter = parameter, threshold = value };

    private static AnimatorCondition Less(string parameter, float value) =>
        new AnimatorCondition { mode = AnimatorConditionMode.Less, parameter = parameter, threshold = value };

    private static AnimatorCondition Grounded() =>
        new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = GroundedParameter, threshold = 1f };

    private static AnimatorCondition Not(string parameter) =>
        new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = parameter, threshold = 0f };
}
