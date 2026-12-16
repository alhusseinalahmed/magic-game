#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Scans Assets/_Animations/ for newly dropped Mixamo FBX clips (Crouch Idle, Crouched Walking,
/// Jumping Up, Floating, Flying, Hit Reaction, Falling To Roll, Falling Back Death),
/// configures Humanoid avatar + root-motion baking + loop settings automatically,
/// and wires snappy states & transitions into Assets/_Animations/Player.controller.
/// </summary>
public static class PlayerAnimatorUpgrader
{
    private const string AnimDir = "Assets/_Animations";
    private const string ControllerPath = "Assets/_Animations/Player.controller";
    private const string ReferenceAvatarFbx = "Assets/_Animations/Vampire A Lusth@Idle (1).fbx";

    [MenuItem("Magic Game/Auto-Wire Mixamo Animations into Player.controller")]
    public static void UpgradePlayerAnimator()
    {
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null)
        {
            Debug.LogError("[PlayerAnimatorUpgrader] Could not find " + ControllerPath);
            return;
        }

        Avatar refAvatar = LoadReferenceAvatar();

        // 1. Ensure all required Animator parameters exist
        EnsureParam(ctrl, "IsCrouching", AnimatorControllerParameterType.Bool);
        EnsureParam(ctrl, "IsFlying", AnimatorControllerParameterType.Bool);
        EnsureParam(ctrl, "FlightSpeed", AnimatorControllerParameterType.Float);
        EnsureParam(ctrl, "IsChargingSuperJump", AnimatorControllerParameterType.Bool);
        EnsureParam(ctrl, "SuperJumpTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "HitTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "HardLandTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "DeathTrigger", AnimatorControllerParameterType.Trigger);

        // 2. Discover & configure any Mixamo FBX clips in Assets/_Animations/
        string[] fbxFiles = Directory.Exists(AnimDir)
            ? Directory.GetFiles(AnimDir, "*.fbx", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();

        AnimationClip clipCrouchIdle = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "crouch idle", "crouch pose", "crouching idle", "male crouch");
        AnimationClip clipCrouchWalk = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "crouched walking", "crouch walk");
        AnimationClip clipSuperJump = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, "jumping up", "big jump", "super jump", "power jump");
        AnimationClip clipFloating = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "floating", "treading water", "hover");
        AnimationClip clipFlying = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "flying", "flight");
        AnimationClip clipHit = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, "hit reaction", "stomach hit", "reaction");
        AnimationClip clipRoll = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, "falling to roll", "hard landing", "roll");
        AnimationClip clipDeath = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, "death", "dying");

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = FindStateByKeywords(sm, "idle");
        AnimatorState runState = FindStateByKeywords(sm, "running", "run");
        AnimatorState fallState = FindStateByKeywords(sm, "falling");
        AnimatorState jumpState = FindStateByKeywords(sm, "jump");

        var wired = new List<string>();

        // 3. Wire Crouch Idle & Crouch Walk
        if (clipCrouchIdle != null)
        {
            AnimatorState crouchIdle = GetOrCreateState(sm, "Crouch Idle", clipCrouchIdle, new Vector3(540f, 180f, 0f));
            wired.Add("Crouch Idle");

            if (idleState != null)
            {
                EnsureTransition(idleState, crouchIdle, 0.08f, false, (AnimatorConditionMode.If, "IsCrouching", 0f));
                EnsureTransition(crouchIdle, idleState, 0.08f, false,
                    (AnimatorConditionMode.IfNot, "IsCrouching", 0f),
                    (AnimatorConditionMode.Less, "Speed", 0.1f));
            }
            if (runState != null)
            {
                EnsureTransition(crouchIdle, runState, 0.08f, false,
                    (AnimatorConditionMode.IfNot, "IsCrouching", 0f),
                    (AnimatorConditionMode.Greater, "Speed", 0.1f));
            }
            if (fallState != null)
            {
                EnsureTransition(crouchIdle, fallState, 0.07f, false, (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            }

            if (clipCrouchWalk != null)
            {
                AnimatorState crouchWalk = GetOrCreateState(sm, "Crouch Walk", clipCrouchWalk, new Vector3(790f, 180f, 0f));
                wired.Add("Crouch Walk");

                EnsureTransition(crouchIdle, crouchWalk, 0.08f, false, (AnimatorConditionMode.Greater, "Speed", 0.15f));
                EnsureTransition(crouchWalk, crouchIdle, 0.08f, false, (AnimatorConditionMode.Less, "Speed", 0.15f));
                if (runState != null)
                    EnsureTransition(crouchWalk, runState, 0.08f, false, (AnimatorConditionMode.IfNot, "IsCrouching", 0f));
                if (fallState != null)
                    EnsureTransition(crouchWalk, fallState, 0.07f, false, (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            }
        }

        // 4. Wire Super Jump Rocket Takeoff
        if (clipSuperJump != null)
        {
            AnimatorState superJump = GetOrCreateState(sm, "Super Jump", clipSuperJump, new Vector3(540f, -120f, 0f));
            superJump.speed = 1.25f;
            wired.Add("Super Jump");

            EnsureAnyStateTransition(sm, superJump, 0.05f, (AnimatorConditionMode.If, "SuperJumpTrigger", 0f));
            if (fallState != null)
                EnsureTransition(superJump, fallState, 0.12f, true, (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            if (idleState != null)
                EnsureTransition(superJump, idleState, 0.06f, false, (AnimatorConditionMode.If, "IsGrounded", 0f));
        }

        // 5. Wire Anime Flight (Floating Hover <-> Directional Flying)
        if (clipFloating != null || clipFlying != null)
        {
            AnimationClip hoverClip = clipFloating != null ? clipFloating : clipFlying;
            AnimationClip flyClip = clipFlying != null ? clipFlying : clipFloating;

            AnimatorState floatState = GetOrCreateState(sm, "Flight Hover", hoverClip, new Vector3(540f, -240f, 0f));
            AnimatorState flyState = GetOrCreateState(sm, "Flight Dash", flyClip, new Vector3(790f, -240f, 0f));
            wired.Add("Flight Hover & Flight Dash");

            if (fallState != null)
            {
                EnsureTransition(fallState, floatState, 0.10f, false,
                    (AnimatorConditionMode.If, "IsFlying", 0f),
                    (AnimatorConditionMode.Less, "FlightSpeed", 3.5f));
                EnsureTransition(fallState, flyState, 0.10f, false,
                    (AnimatorConditionMode.If, "IsFlying", 0f),
                    (AnimatorConditionMode.Greater, "FlightSpeed", 3.5f));
            }
            if (jumpState != null)
            {
                EnsureTransition(jumpState, floatState, 0.10f, false, (AnimatorConditionMode.If, "IsFlying", 0f));
            }

            EnsureTransition(floatState, flyState, 0.12f, false, (AnimatorConditionMode.Greater, "FlightSpeed", 3.5f));
            EnsureTransition(flyState, floatState, 0.14f, false, (AnimatorConditionMode.Less, "FlightSpeed", 3.0f));

            if (fallState != null)
            {
                EnsureTransition(floatState, fallState, 0.08f, false,
                    (AnimatorConditionMode.IfNot, "IsFlying", 0f),
                    (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
                EnsureTransition(flyState, fallState, 0.08f, false,
                    (AnimatorConditionMode.IfNot, "IsFlying", 0f),
                    (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            }
            if (idleState != null)
            {
                EnsureTransition(floatState, idleState, 0.06f, false, (AnimatorConditionMode.If, "IsGrounded", 0f));
                EnsureTransition(flyState, idleState, 0.06f, false, (AnimatorConditionMode.If, "IsGrounded", 0f));
            }
        }

        // 6. Wire Hit Reaction
        if (clipHit != null)
        {
            AnimatorState hitState = GetOrCreateState(sm, "Hit Reaction", clipHit, new Vector3(540f, 300f, 0f));
            hitState.speed = 1.45f;
            wired.Add("Hit Reaction");

            EnsureAnyStateTransition(sm, hitState, 0.04f, (AnimatorConditionMode.If, "HitTrigger", 0f));
            if (idleState != null)
                EnsureTransition(hitState, idleState, 0.10f, true);
        }

        // 7. Wire Hard Landing / Momentum Roll
        if (clipRoll != null)
        {
            AnimatorState rollState = GetOrCreateState(sm, "Hard Landing Roll", clipRoll, new Vector3(790f, 300f, 0f));
            rollState.speed = 1.35f;
            wired.Add("Hard Landing Roll");

            EnsureAnyStateTransition(sm, rollState, 0.05f, (AnimatorConditionMode.If, "HardLandTrigger", 0f));
            if (runState != null)
                EnsureTransition(rollState, runState, 0.10f, true, (AnimatorConditionMode.Greater, "Speed", 0.2f));
            if (idleState != null)
                EnsureTransition(rollState, idleState, 0.10f, true, (AnimatorConditionMode.Less, "Speed", 0.2f));
        }

        // 8. Wire Death
        if (clipDeath != null)
        {
            AnimatorState deathState = GetOrCreateState(sm, "Death", clipDeath, new Vector3(540f, 400f, 0f));
            wired.Add("Death");
            EnsureAnyStateTransition(sm, deathState, 0.06f, (AnimatorConditionMode.If, "DeathTrigger", 0f));
            if (idleState != null)
                EnsureTransition(deathState, idleState, 0.10f, true);
        }

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        string summary = wired.Count > 0 ? string.Join(", ", wired) : "none yet (drop Mixamo .fbx clips into Assets/_Animations/ and re-run!)";
        Debug.Log($"[PlayerAnimatorUpgrader] Parameters ensured on Player.controller. Wired Mixamo states: {summary}");
    }

    private static Avatar LoadReferenceAvatar()
    {
        UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(ReferenceAvatarFbx);
        foreach (var o in objs)
        {
            if (o is Avatar av) return av;
        }
        return null;
    }

    private static AnimationClip FindAndConfigureClip(string[] fbxFiles, Avatar refAvatar, bool loop, params string[] keywords)
    {
        foreach (string rawPath in fbxFiles)
        {
            string assetPath = rawPath.Replace('\\', '/');
            string lowerName = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool match = keywords.Any(k => lowerName.Contains(k));
            if (!match) continue;

            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    changed = true;
                }
                if (refAvatar != null && importer.sourceAvatar != refAvatar)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = refAvatar;
                    changed = true;
                }

                var clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = importer.defaultClipAnimations;

                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i].loopTime != loop || !clips[i].lockRootRotation || !clips[i].lockRootHeightY || !clips[i].lockRootPositionXZ)
                        {
                            clips[i].loopTime = loop;
                            clips[i].lockRootRotation = true;
                            clips[i].lockRootHeightY = true;
                            clips[i].lockRootPositionXZ = true;
                            clips[i].keepOriginalOrientation = true;
                            clips[i].keepOriginalPositionY = true;
                            clips[i].keepOriginalPositionXZ = true;
                            changed = true;
                        }
                    }
                    importer.clipAnimations = clips;
                }

                if (changed)
                    importer.SaveAndReimport();
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (var obj in subAssets)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
        }
        return null;
    }

    private static void EnsureParam(AnimatorController ctrl, string name, AnimatorControllerParameterType type)
    {
        if (ctrl.parameters.Any(p => p.name == name)) return;
        ctrl.AddParameter(name, type);
    }

    private static AnimatorState FindStateByKeywords(AnimatorStateMachine sm, params string[] keywords)
    {
        foreach (var child in sm.states)
        {
            string n = child.state.name.ToLowerInvariant();
            if (keywords.Any(k => n.Contains(k)))
                return child.state;
        }
        return null;
    }

    private static AnimatorState GetOrCreateState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
    {
        foreach (var child in sm.states)
        {
            if (child.state.name == name)
            {
                child.state.motion = clip;
                return child.state;
            }
        }
        AnimatorState st = sm.AddState(name, pos);
        st.motion = clip;
        return st;
    }

    private static void EnsureTransition(
        AnimatorState from,
        AnimatorState to,
        float duration,
        bool hasExitTime,
        params (AnimatorConditionMode mode, string param, float threshold)[] conditions)
    {
        foreach (var existing in from.transitions)
        {
            if (existing.destinationState == to)
                return;
        }

        var tr = from.AddTransition(to);
        tr.hasExitTime = hasExitTime;
        tr.exitTime = hasExitTime ? 0.85f : 0f;
        tr.duration = duration;
        tr.interruptionSource = TransitionInterruptionSource.Destination;
        foreach (var c in conditions)
            tr.AddCondition(c.mode, c.threshold, c.param);
    }

    private static void EnsureAnyStateTransition(
        AnimatorStateMachine sm,
        AnimatorState to,
        float duration,
        params (AnimatorConditionMode mode, string param, float threshold)[] conditions)
    {
        foreach (var existing in sm.anyStateTransitions)
        {
            if (existing.destinationState == to)
                return;
        }

        var tr = sm.AddAnyStateTransition(to);
        tr.hasExitTime = false;
        tr.duration = duration;
        tr.canTransitionToSelf = false;
        tr.interruptionSource = TransitionInterruptionSource.Destination;
        foreach (var c in conditions)
            tr.AddCondition(c.mode, c.threshold, c.param);
    }
}
#endif
