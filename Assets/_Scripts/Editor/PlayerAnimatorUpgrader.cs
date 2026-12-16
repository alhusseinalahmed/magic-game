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
        EnsureParam(ctrl, "IsSuperJumping", AnimatorControllerParameterType.Bool);
        EnsureParam(ctrl, "SuperJumpTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "HitTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "HardLandTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "DeathTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "SwordSlashTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParam(ctrl, "SwordComboIndex", AnimatorControllerParameterType.Int);
        EnsureParam(ctrl, "IsGreatsword", AnimatorControllerParameterType.Bool);
        EnsureParam(ctrl, "SwordSpeedMult", AnimatorControllerParameterType.Float);
        EnsureParam(ctrl, "IsWeaponDrawn", AnimatorControllerParameterType.Bool);

        // 2. Discover & configure any Mixamo FBX clips in Assets/_Animations/
        string[] fbxFiles = Directory.Exists(AnimDir)
            ? Directory.GetFiles(AnimDir, "*.fbx", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();

        AnimationClip clipCrouchIdle = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "crouch idle", "crouch pose", "crouching idle", "male crouch");
        AnimationClip clipCrouchWalk = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "crouched walking", "crouch walk");
        AnimationClip clipSuperJump = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, "jumping up", "big jump", "super jump", "power jump");
        AnimationClip clipDynamicPose = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "male dynamic pose", "dynamic pose");
        AnimationClip clipFloating = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "floating", "treading water", "hover");
        AnimationClip clipFlying = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, "flying", "flight");
        AnimationClip clipHit = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, "hit reaction", "stomach hit", "reaction");
        AnimationClip clipDeath = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, "death", "dying");
        // Pure 2-Handed Great Sword combo set (100% consistent 2H grip from Idle -> Hit 1 -> Mirrored Hit 2 -> High Spin Hit 3!)
        AnimationClip clipSwordIdle = FindAndConfigureClip(fbxFiles, refAvatar, loop: true, bakeXZ: true, "great sword idle", "sword idle");
        AnimationClip clipGreatSlash = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, 12f, 56f, "great sword slash");
        AnimationClip clipHighSpin = FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, 14f, 78f, "great sword high spin", "high spin attack");
        // Keep Great Sword Casting configured & trimmed cleanly too if needed later
        FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, 8f, 46f, "great sword casting");

        AnimationClip clipSword1 = clipGreatSlash ?? FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, 24f, 58f, "sword and shield attack");
        AnimationClip clipSword2 = clipGreatSlash ?? FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, 45f, 82f, "outward slash");
        AnimationClip clipSword3 = clipHighSpin ?? FindAndConfigureClip(fbxFiles, refAvatar, loop: false, bakeXZ: true, 24f, 70f, "spin attack");
        bool mirrorHit2 = clipGreatSlash != null;

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = FindStateExact(sm, "Idle") ?? FindStateByKeywords(sm, "idle");
        AnimatorState runState = FindStateExact(sm, "Running") ?? FindStateByKeywords(sm, "running", "run");
        AnimatorState slideState = FindStateExact(sm, "Running Slide") ?? FindStateByKeywords(sm, "slide");
        AnimatorState fallState = FindStateExact(sm, "Falling Idle") ?? FindStateByKeywords(sm, "falling");
        AnimatorState jumpState = FindStateExact(sm, "Jump") ?? FindStateByKeywords(sm, "jump");

        // Clean any accidental Crouch transitions on Falling Idle from an earlier substring match
        if (fallState != null)
        {
            foreach (var tr in fallState.transitions.ToArray())
            {
                if (tr.destinationState != null && (tr.destinationState.name == "Crouch Idle" || tr.destinationState.name == "Crouch Walk"))
                    fallState.RemoveTransition(tr);
            }
        }
        if (slideState != null)
        {
            foreach (var tr in slideState.transitions.ToArray())
            {
                if (tr.destinationState != null && tr.destinationState.name == "Crouch Walk")
                    slideState.RemoveTransition(tr);
            }
        }
        AnimatorState existingFlight = FindStateExact(sm, "Anime Flight");
        if (existingFlight != null)
        {
            foreach (var tr in existingFlight.transitions.ToArray())
                existingFlight.RemoveTransition(tr);
        }
        AnimatorState existingCrouchIdle = FindStateExact(sm, "Crouch Idle");
        if (existingCrouchIdle != null)
        {
            foreach (var tr in existingCrouchIdle.transitions.ToArray())
                existingCrouchIdle.RemoveTransition(tr);
        }
        AnimatorState existingCrouchWalk = FindStateExact(sm, "Crouch Walk");
        if (existingCrouchWalk != null)
        {
            foreach (var tr in existingCrouchWalk.transitions.ToArray())
                existingCrouchWalk.RemoveTransition(tr);
        }
        AnimatorState existingSuperJump = FindStateExact(sm, "Super Jump");
        if (existingSuperJump != null)
        {
            foreach (var tr in existingSuperJump.transitions.ToArray())
                existingSuperJump.RemoveTransition(tr);
        }
        AnimatorState existingHit = FindStateExact(sm, "Hit Reaction");
        if (existingHit != null)
        {
            foreach (var tr in existingHit.transitions.ToArray())
                existingHit.RemoveTransition(tr);
        }
        // Remove Hard Landing Roll state if present (keeping crisp superhero landing & knee-dip instead!)
        AnimatorState existingRoll = FindStateExact(sm, "Hard Landing Roll");
        if (existingRoll != null)
        {
            foreach (var tr in sm.anyStateTransitions.ToArray())
            {
                if (tr.destinationState == existingRoll)
                    sm.RemoveAnyStateTransition(tr);
            }
            sm.RemoveState(existingRoll);
        }
        AnimatorState existingDeath = FindStateExact(sm, "Death");
        if (existingDeath != null)
        {
            foreach (var tr in existingDeath.transitions.ToArray())
                existingDeath.RemoveTransition(tr);
        }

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
                EnsureTransition(runState, crouchIdle, 0.08f, false,
                    (AnimatorConditionMode.If, "IsCrouching", 0f),
                    (AnimatorConditionMode.IfNot, "IsSliding", 0f),
                    (AnimatorConditionMode.Less, "Speed", 0.15f));
                EnsureTransition(crouchIdle, runState, 0.08f, false,
                    (AnimatorConditionMode.IfNot, "IsCrouching", 0f),
                    (AnimatorConditionMode.Greater, "Speed", 0.1f));
            }
            if (slideState != null)
            {
                EnsureTransition(slideState, crouchIdle, 0.10f, false,
                    (AnimatorConditionMode.IfNot, "IsSliding", 0f),
                    (AnimatorConditionMode.If, "IsCrouching", 0f));
            }
            if (fallState != null)
            {
                EnsureTransition(crouchIdle, fallState, 0.07f, false, (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            }

            if (clipCrouchWalk != null)
            {
                AnimatorState crouchWalk = GetOrCreateState(sm, "Crouch Walk", clipCrouchWalk, new Vector3(790f, 180f, 0f));
                crouchWalk.speed = 1.25f;
                wired.Add("Crouch Walk");

                EnsureTransition(crouchIdle, crouchWalk, 0.08f, false, (AnimatorConditionMode.Greater, "Speed", 0.15f));
                EnsureTransition(crouchWalk, crouchIdle, 0.08f, false, (AnimatorConditionMode.Less, "Speed", 0.15f));
                if (runState != null)
                {
                    EnsureTransition(runState, crouchWalk, 0.08f, false,
                        (AnimatorConditionMode.If, "IsCrouching", 0f),
                        (AnimatorConditionMode.IfNot, "IsSliding", 0f),
                        (AnimatorConditionMode.Greater, "Speed", 0.15f));
                    EnsureTransition(crouchWalk, runState, 0.08f, false, (AnimatorConditionMode.IfNot, "IsCrouching", 0f));
                }
                if (fallState != null)
                    EnsureTransition(crouchWalk, fallState, 0.07f, false, (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            }
        }

        // 4. Wire Super Jump Rocket Takeoff
        if (clipSuperJump != null)
        {
            AnimatorState superJump = GetOrCreateState(sm, "Super Jump", clipSuperJump, new Vector3(540f, -120f, 0f));
            superJump.speed = 1.15f;
            wired.Add("Super Jump (Jumping Up)");

            EnsureAnyStateTransition(sm, superJump, 0.04f, (AnimatorConditionMode.If, "SuperJumpTrigger", 0f));
            if (fallState != null)
                EnsureTransition(superJump, fallState, 0.14f, true, (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            if (idleState != null)
                EnsureTransition(superJump, idleState, 0.06f, false, (AnimatorConditionMode.If, "IsGrounded", 0f));
        }

        // 5. Wire Anime Flight (Male Dynamic Pose eerie hover <-> Floating drift <-> Flying dash!)
        if (clipDynamicPose != null || clipFloating != null || clipFlying != null)
        {
            // Prefer Male Dynamic Pose for eerie upright vampire hover, with Floating as gentle mid-drift or fallback
            AnimationClip hoverClip = clipDynamicPose != null ? clipDynamicPose : (clipFloating != null ? clipFloating : clipFlying);
            AnimationClip flyClip = clipFlying != null ? clipFlying : (clipFloating != null ? clipFloating : clipDynamicPose);

            // Build a smooth 1D Flight BlendTree (0 = Male Dynamic Pose eerie hover, 4 = Floating drift, 10 = Flying dash!)
            BlendTree flightTree;
            AnimatorState flightState = GetOrCreateBlendTreeState(ctrl, sm, "Anime Flight", "FlightSpeed", new Vector3(560f, -240f, 0f), out flightTree);
            flightTree.children = Array.Empty<ChildMotion>();

            if (clipDynamicPose != null && clipFloating != null && clipFlying != null)
            {
                flightTree.AddChild(clipDynamicPose, 0f);
                flightTree.AddChild(clipFloating, 2.8f);
                flightTree.AddChild(clipFlying, 6.5f);
                wired.Add("Anime Flight BlendTree (Male Dynamic Pose -> Floating -> Flying)");
            }
            else
            {
                flightTree.AddChild(hoverClip, 0f);
                flightTree.AddChild(flyClip, 8.5f);
                wired.Add($"Anime Flight BlendTree ({hoverClip.name} -> {flyClip.name})");
            }

            if (fallState != null)
            {
                EnsureTransition(fallState, flightState, 0.12f, false, (AnimatorConditionMode.If, "IsFlying", 0f));
                EnsureTransition(flightState, fallState, 0.09f, false,
                    (AnimatorConditionMode.IfNot, "IsFlying", 0f),
                    (AnimatorConditionMode.IfNot, "IsGrounded", 0f));
            }
            if (jumpState != null)
            {
                EnsureTransition(jumpState, flightState, 0.12f, false, (AnimatorConditionMode.If, "IsFlying", 0f));
            }
            AnimatorState superJumpRef = FindStateByKeywords(sm, "super jump");
            if (superJumpRef != null)
            {
                EnsureTransition(superJumpRef, flightState, 0.12f, false, (AnimatorConditionMode.If, "IsFlying", 0f));
            }
            if (idleState != null)
            {
                EnsureTransition(flightState, idleState, 0.06f, false, (AnimatorConditionMode.If, "IsGrounded", 0f));
            }
        }

        // 6. Wire Hit Reaction (snappy combat stagger)
        if (clipHit != null)
        {
            AnimatorState hitState = GetOrCreateState(sm, "Hit Reaction", clipHit, new Vector3(540f, 300f, 0f));
            hitState.speed = 1.85f;
            wired.Add("Hit Reaction (Stomach Hit)");

            EnsureAnyStateTransition(sm, hitState, 0.04f, (AnimatorConditionMode.If, "HitTrigger", 0f));
            if (idleState != null)
                EnsureTransition(hitState, idleState, 0.10f, true, exitTimeOverride: 0.55f);
        }

        // 7. Wire Death
        if (clipDeath != null)
        {
            AnimatorState deathState = GetOrCreateState(sm, "Death", clipDeath, new Vector3(540f, 400f, 0f));
            deathState.speed = 1.15f;
            wired.Add("Death (Standing Death Backward)");
            EnsureAnyStateTransition(sm, deathState, 0.06f, (AnimatorConditionMode.If, "DeathTrigger", 0f));
            if (idleState != null)
                EnsureTransition(deathState, idleState, 0.12f, true, exitTimeOverride: 0.92f);
        }

        // 9. Guard AnyState -> Jump and AnyState -> Falling Idle so they never interrupt Anime Flight or Super Jump!
        foreach (var tr in sm.anyStateTransitions)
        {
            string dest = tr.destinationState != null ? tr.destinationState.name : "";
            if (dest == "Jump" || dest == "Falling Idle")
            {
                if (!tr.conditions.Any(c => c.parameter == "IsFlying" && c.mode == AnimatorConditionMode.IfNot))
                    tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");
            }
            if (dest == "Jump")
            {
                if (!tr.conditions.Any(c => c.parameter == "IsSuperJumping" && c.mode == AnimatorConditionMode.IfNot))
                    tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSuperJumping");
            }
        }
        AnimatorState flightRef = FindStateExact(sm, "Anime Flight");
        if (flightRef != null)
            EnsureAnyStateTransition(sm, flightRef, 0.12f, (AnimatorConditionMode.If, "IsFlying", 0f));

        // 10. Wire Upper-Body Mixamo Sword Combo Layer (Layer 1 with Upperbody.mask) so you can slash while running, jumping, or flying!
        if (clipSword1 != null || clipSword2 != null || clipSword3 != null)
        {
            AnimationClip c1 = clipSword1 ?? clipSword2 ?? clipSword3;
            AnimationClip c2 = clipSword2 ?? clipSword3 ?? c1;
            AnimationClip c3 = clipSword3 ?? clipSword1 ?? c2;

            if (ctrl.layers.Length > 1)
            {
                AnimatorStateMachine upperSm = ctrl.layers[1].stateMachine;
                AnimatorState emptyUpper = FindStateExact(upperSm, "None") ?? FindStateExact(upperSm, "Empty") ?? FindStateExact(upperSm, "New State") ?? upperSm.defaultState;
                if (emptyUpper == null)
                {
                    emptyUpper = upperSm.AddState("None", new Vector3(240f, 120f, 0f));
                    upperSm.defaultState = emptyUpper;
                }

                // Wire Drawn Sword Idle stance (Great Sword Idle) on Upperbody layer while weapon is materialized!
                AnimatorState swordIdle = null;
                if (clipSwordIdle != null)
                {
                    swordIdle = GetOrCreateState(upperSm, "Sword Idle", clipSwordIdle, new Vector3(240f, 260f, 0f));
                    foreach (var tr in emptyUpper.transitions.ToArray())
                    {
                        if (tr.destinationState == swordIdle)
                            emptyUpper.RemoveTransition(tr);
                    }
                    foreach (var tr in swordIdle.transitions.ToArray())
                        swordIdle.RemoveTransition(tr);

                    EnsureTransition(emptyUpper, swordIdle, 0.12f, false, (AnimatorConditionMode.If, "IsWeaponDrawn", 0f));
                    EnsureTransition(swordIdle, emptyUpper, 0.14f, false, (AnimatorConditionMode.IfNot, "IsWeaponDrawn", 0f));
                    wired.Add($"Drawn Sword Idle ({clipSwordIdle.name})");
                }

                AnimatorState s1 = GetOrCreateState(upperSm, "Sword Slash 1", c1, new Vector3(520f, 20f, 0f));
                AnimatorState s2 = GetOrCreateState(upperSm, "Sword Slash 2", c2, new Vector3(520f, 120f, 0f));
                AnimatorState s3 = GetOrCreateState(upperSm, "Sword Slash 3", c3, new Vector3(520f, 220f, 0f));
                s1.mirror = false;
                s2.mirror = mirrorHit2;
                s3.mirror = false;
                s1.speed = 1.95f;
                s2.speed = 2.05f;
                s3.speed = 2.05f;
                s1.speedParameterActive = true;
                s1.speedParameter = "SwordSpeedMult";
                s2.speedParameterActive = true;
                s2.speedParameter = "SwordSpeedMult";
                s3.speedParameterActive = true;
                s3.speedParameter = "SwordSpeedMult";

                foreach (var st in new[] { s1, s2, s3 })
                {
                    foreach (var tr in st.transitions.ToArray())
                        st.RemoveTransition(tr);

                    if (swordIdle != null)
                    {
                        EnsureTransition(st, swordIdle, 0.10f, true, exitTimeOverride: 0.84f, conditions: new[] { (AnimatorConditionMode.If, "IsWeaponDrawn", 0f) });
                        EnsureTransition(st, emptyUpper, 0.10f, true, exitTimeOverride: 0.84f, conditions: new[] { (AnimatorConditionMode.IfNot, "IsWeaponDrawn", 0f) });
                    }
                    else
                    {
                        EnsureTransition(st, emptyUpper, 0.08f, true, exitTimeOverride: 0.84f);
                    }
                }

                foreach (var tr in upperSm.anyStateTransitions.ToArray())
                {
                    if (tr.destinationState == s1 || tr.destinationState == s2 || tr.destinationState == s3)
                        upperSm.RemoveAnyStateTransition(tr);
                }

                EnsureAnyStateTransition(upperSm, s1, 0.025f,
                    (AnimatorConditionMode.If, "SwordSlashTrigger", 0f),
                    (AnimatorConditionMode.Equals, "SwordComboIndex", 0f));
                EnsureAnyStateTransition(upperSm, s2, 0.025f,
                    (AnimatorConditionMode.If, "SwordSlashTrigger", 0f),
                    (AnimatorConditionMode.Equals, "SwordComboIndex", 1f));
                EnsureAnyStateTransition(upperSm, s3, 0.03f,
                    (AnimatorConditionMode.If, "SwordSlashTrigger", 0f),
                    (AnimatorConditionMode.Equals, "SwordComboIndex", 2f));

                wired.Add($"Upper-Body Sword Combo ({c1.name} / {c2.name} / {c3.name})");
            }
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
        return FindAndConfigureClip(fbxFiles, refAvatar, loop, bakeXZ: true, keywords);
    }

    private static AnimationClip FindAndConfigureClip(string[] fbxFiles, Avatar refAvatar, bool loop, bool bakeXZ, params string[] keywords)
    {
        return FindAndConfigureClip(fbxFiles, refAvatar, loop, bakeXZ, -1f, -1f, keywords);
    }

    private static AnimationClip FindAndConfigureClip(string[] fbxFiles, Avatar refAvatar, bool loop, bool bakeXZ, float trimStartFrame, float trimEndFrame, params string[] keywords)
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
                    var defaults = importer.defaultClipAnimations;
                    for (int i = 0; i < clips.Length; i++)
                    {
                        float maxFrame = (defaults != null && i < defaults.Length) ? defaults[i].lastFrame : clips[i].lastFrame;
                        float wantFirst = trimStartFrame >= 0f ? Mathf.Clamp(trimStartFrame, 0f, maxFrame - 5f) : clips[i].firstFrame;
                        float wantLast = trimEndFrame > wantFirst ? Mathf.Clamp(trimEndFrame, wantFirst + 5f, maxFrame) : clips[i].lastFrame;

                        if (clips[i].loopTime != loop || !clips[i].lockRootRotation || !clips[i].lockRootHeightY
                            || clips[i].lockRootPositionXZ != bakeXZ
                            || Mathf.Abs(clips[i].firstFrame - wantFirst) > 0.5f
                            || Mathf.Abs(clips[i].lastFrame - wantLast) > 0.5f)
                        {
                            clips[i].loopTime = loop;
                            clips[i].lockRootRotation = true;
                            clips[i].lockRootHeightY = true;
                            clips[i].lockRootPositionXZ = bakeXZ;
                            clips[i].keepOriginalOrientation = true;
                            clips[i].keepOriginalPositionY = true;
                            clips[i].keepOriginalPositionXZ = bakeXZ;
                            clips[i].firstFrame = wantFirst;
                            clips[i].lastFrame = wantLast;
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

    private static AnimatorState FindStateExact(AnimatorStateMachine sm, string exactName)
    {
        foreach (var child in sm.states)
        {
            if (string.Equals(child.state.name, exactName, StringComparison.OrdinalIgnoreCase))
                return child.state;
        }
        return null;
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

    private static AnimatorState GetOrCreateBlendTreeState(
        AnimatorController ctrl,
        AnimatorStateMachine sm,
        string name,
        string blendParam,
        Vector3 pos,
        out BlendTree tree)
    {
        foreach (var child in sm.states)
        {
            if (child.state.name == name)
            {
                if (child.state.motion is BlendTree existingTree)
                {
                    tree = existingTree;
                    tree.blendParameter = blendParam;
                    return child.state;
                }
                tree = new BlendTree { name = name + "_Tree", blendType = BlendTreeType.Simple1D, blendParameter = blendParam, useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, ctrl);
                child.state.motion = tree;
                return child.state;
            }
        }

        tree = new BlendTree { name = name + "_Tree", blendType = BlendTreeType.Simple1D, blendParameter = blendParam, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, ctrl);
        AnimatorState st = sm.AddState(name, pos);
        st.motion = tree;
        return st;
    }

    private static void EnsureTransition(
        AnimatorState from,
        AnimatorState to,
        float duration,
        bool hasExitTime,
        params (AnimatorConditionMode mode, string param, float threshold)[] conditions)
    {
        EnsureTransition(from, to, duration, hasExitTime, 0.85f, conditions);
    }

    private static void EnsureTransition(
        AnimatorState from,
        AnimatorState to,
        float duration,
        bool hasExitTime,
        float exitTimeOverride,
        params (AnimatorConditionMode mode, string param, float threshold)[] conditions)
    {
        foreach (var existing in from.transitions)
        {
            if (existing.destinationState == to)
                return;
        }

        var tr = from.AddTransition(to);
        tr.hasExitTime = hasExitTime;
        tr.exitTime = hasExitTime ? exitTimeOverride : 0f;
        tr.duration = duration;
        tr.interruptionSource = TransitionInterruptionSource.Destination;
        if (conditions != null)
        {
            foreach (var c in conditions)
                tr.AddCondition(c.mode, c.threshold, c.param);
        }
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
