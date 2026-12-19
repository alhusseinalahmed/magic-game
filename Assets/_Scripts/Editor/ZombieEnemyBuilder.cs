#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the Mixamo-rigged Yaku Zombie Vault Guardian AnimatorController (with randomized Idle,
/// Attack, Hit, Walk/Run, and Wake transitions) and generates all 3 Vault Guardian prefabs in
/// Assets/_Prefabs/Enemies/ so they seamlessly animate AND slice cleanly in half with Cleave!
/// </summary>
public static class ZombieEnemyBuilder
{
    private const string ModelPath = "Assets/_Models/Yaku/Yaku J Ignite.fbx";
    private const string AnimDir = "Assets/_Animations/Enemy";
    private const string ControllerPath = "Assets/_Animations/Enemy/ZombieEnemy.controller";
    private const string PrefabDir = "Assets/_Prefabs/Enemies";
    private const string MatDir = "Assets/_Environment/EnemyMaterials";

    [MenuItem("Magic Game/Build Mixamo Zombie Vault Guardian Prefabs")]
    public static void BuildAllZombieGuardians()
    {
        EnsureFolder(PrefabDir);
        EnsureFolder(MatDir);

        // 1. Configure Yaku J Ignite.fbx as Humanoid & extract embedded materials/textures if needed
        Avatar yakuAvatar = ConfigureBaseCharacterModel(ModelPath);
        if (yakuAvatar == null)
        {
            Debug.LogError("[ZombieEnemyBuilder] Failed to load Humanoid Avatar from " + ModelPath);
            return;
        }

        // 2. Build ZombieEnemy.controller, flush to disk, and reload persisted asset BEFORE binding to prefabs!
        AnimatorController ctrl = BuildZombieAnimatorController(yakuAvatar);
        AssetDatabase.SaveAssets();
        ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        // 3. Generate stylized tinted URP materials for the 3 Vault Guardian archetypes
        Material shieldMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Mat_AnimeShieldBarrier.mat");
        Material stalkerMat = CreateZombieVariantMaterial("Mat_Zombie_CavernStalker", new Color(0.72f, 0.88f, 0.76f), new Color(0.08f, 0.28f, 0.14f));
        Material crystalMat = CreateZombieVariantMaterial("Mat_Zombie_CrystalHusk", new Color(0.84f, 0.62f, 1.0f), new Color(0.45f, 0.12f, 0.75f));
        Material bruteMat = CreateZombieVariantMaterial("Mat_Zombie_CryptBrute", new Color(0.95f, 0.76f, 0.56f), new Color(0.42f, 0.18f, 0.04f));

        // 4. Build the 3 Mixamo Zombie Prefabs (preserving exact paths used by MineWorldGrid & CombatArenaManager!)
        BuildGuardianPrefab("Enemy_ShadowStriker", EnemyArchetype.Striker, ctrl, stalkerMat, shieldMat, scale: 1.02f, maxHp: 3);
        BuildGuardianPrefab("Enemy_CrystalSentinel", EnemyArchetype.Caster, ctrl, crystalMat, shieldMat, scale: 1.04f, maxHp: 3);
        BuildGuardianPrefab("Enemy_RunicGolem", EnemyArchetype.ShieldedHeavy, ctrl, bruteMat, shieldMat, scale: 1.32f, maxHp: 5);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ZombieEnemyBuilder] Built all 3 Mixamo-rigged Yaku Zombie Vault Guardian prefabs + ZombieEnemy.controller!");
    }

    private static Avatar ConfigureBaseCharacterModel(string path)
    {
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) return null;

        bool changed = false;
        if (mi.animationType != ModelImporterAnimationType.Human)
        {
            mi.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }
        if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
        {
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            changed = true;
        }
        if (changed)
            mi.SaveAndReimport();

        // Extract embedded textures if present so URP materials render crisply
        string texDir = "Assets/_Models/Yaku/Textures";
        if (!AssetDatabase.IsValidFolder(texDir))
        {
            AssetDatabase.CreateFolder("Assets/_Models/Yaku", "Textures");
            mi.ExtractTextures(texDir);
            mi.SaveAndReimport();
        }

        foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (o is Avatar av) return av;
        }
        return null;
    }

    private static AnimatorController BuildZombieAnimatorController(Avatar yakuAvatar)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("LocoSpeedMult", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IdleIndex", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("AttackIndex", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("HitTrigger", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("HitIndex", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("WakeTrigger", AnimatorControllerParameterType.Trigger);

        string[] fbxFiles = Directory.Exists(AnimDir)
            ? Directory.GetFiles(AnimDir, "*.fbx", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();

        // Configure looping idle & movement clips
        AnimationClip[] idles =
        {
            ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "zombie idle.fbx"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "zombie idle (1)"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "zombie idle (2)"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "scratch idle"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "thriller idle")
        };

        AnimationClip clipWalk = ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "walking");
        AnimationClip clipRun = ConfigureClip(fbxFiles, yakuAvatar, loop: true, bakeXZ: true, "zombie running");
        AnimationClip clipWake = ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "transition");

        AnimationClip[] attacks =
        {
            ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "zombie attack.fbx"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "zombie attack (1)"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "zombie punching.fbx"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "zombie punching (1)")
        };

        AnimationClip[] hits =
        {
            ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "reaction hit.fbx"),
            ConfigureClip(fbxFiles, yakuAvatar, loop: false, bakeXZ: true, "reaction hit (1)")
        };

        AnimationClip fallbackIdle = idles.FirstOrDefault(c => c != null) ?? clipWalk;
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        // Build foot-synced Walk/Run locomotion BlendTree
        BlendTree locoTree;
        AnimatorState locoState = ctrl.CreateBlendTreeInController("Locomotion", out locoTree, 0);
        locoState.motion = locoTree;
        locoState.speedParameterActive = true;
        locoState.speedParameter = "LocoSpeedMult";
        locoTree.blendParameter = "MoveSpeed";
        locoTree.blendType = BlendTreeType.Simple1D;
        if (clipWalk != null) locoTree.AddChild(clipWalk, 1.4f);
        if (clipRun != null) locoTree.AddChild(clipRun, 3.5f);

        // Build 5 randomized Idle states
        AnimatorState[] idleStates = new AnimatorState[5];
        for (int i = 0; i < 5; i++)
        {
            AnimatorState st = sm.AddState($"Idle {i}", new Vector3(260f, -120f + i * 65f, 0f));
            st.motion = idles[i] ?? fallbackIdle;
            idleStates[i] = st;
            if (i == 0) sm.defaultState = st;

            // Idle -> Locomotion ONLY when actually moving!
            var toMove = st.AddTransition(locoState);
            toMove.hasExitTime = false;
            toMove.duration = 0.12f;
            toMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

            // Locomotion -> Idle i immediately when feet stop!
            var fromMove = locoState.AddTransition(st);
            fromMove.hasExitTime = false;
            fromMove.duration = 0.12f;
            fromMove.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
            fromMove.AddCondition(AnimatorConditionMode.Equals, i, "IdleIndex");
        }

        // Cross-blend cleanly between randomized Idle variations while standing guard
        for (int i = 0; i < 5; i++)
        {
            int next = (i + 1) % 5;
            var tr = idleStates[i].AddTransition(idleStates[next]);
            tr.hasExitTime = false;
            tr.duration = 0.35f;
            tr.AddCondition(AnimatorConditionMode.Equals, next, "IdleIndex");
        }

        // Wake-Up Transition state
        if (clipWake != null)
        {
            AnimatorState wakeSt = sm.AddState("Wake Up", new Vector3(560f, -180f, 0f));
            wakeSt.motion = clipWake;
            wakeSt.speed = 1.65f;
            var anyWake = sm.AddAnyStateTransition(wakeSt);
            anyWake.hasExitTime = false;
            anyWake.duration = 0.08f;
            anyWake.AddCondition(AnimatorConditionMode.If, 0f, "WakeTrigger");

            var wakeToIdle = wakeSt.AddTransition(idleStates[0]);
            wakeToIdle.hasExitTime = true;
            wakeToIdle.exitTime = 0.78f;
            wakeToIdle.duration = 0.12f;
            wakeToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            var wakeToMove = wakeSt.AddTransition(locoState);
            wakeToMove.hasExitTime = true;
            wakeToMove.exitTime = 0.78f;
            wakeToMove.duration = 0.12f;
            wakeToMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        }

        // 4 Randomized Attack states (exit cleanly to Idle when planted, or Locomotion when chasing!)
        AnimationClip fallbackAtk = attacks.FirstOrDefault(c => c != null);
        for (int i = 0; i < 4; i++)
        {
            AnimatorState atk = sm.AddState($"Attack {i}", new Vector3(560f, -60f + i * 65f, 0f));
            atk.motion = attacks[i] ?? fallbackAtk;
            atk.speed = 1.45f;

            var anyAtk = sm.AddAnyStateTransition(atk);
            anyAtk.hasExitTime = false;
            anyAtk.duration = 0.06f;
            anyAtk.AddCondition(AnimatorConditionMode.If, 0f, "AttackTrigger");
            anyAtk.AddCondition(AnimatorConditionMode.Equals, i, "AttackIndex");

            var doneIdle = atk.AddTransition(idleStates[0]);
            doneIdle.hasExitTime = true;
            doneIdle.exitTime = 0.85f;
            doneIdle.duration = 0.12f;
            doneIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            var doneMove = atk.AddTransition(locoState);
            doneMove.hasExitTime = true;
            doneMove.exitTime = 0.85f;
            doneMove.duration = 0.12f;
            doneMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        }

        // 2 Randomized Hit-Reaction states
        AnimationClip fallbackHit = hits.FirstOrDefault(c => c != null);
        for (int i = 0; i < 2; i++)
        {
            AnimatorState hit = sm.AddState($"Hit {i}", new Vector3(560f, 220f + i * 65f, 0f));
            hit.motion = hits[i] ?? fallbackHit;
            hit.speed = 1.5f;

            var anyHit = sm.AddAnyStateTransition(hit);
            anyHit.hasExitTime = false;
            anyHit.duration = 0.04f;
            anyHit.AddCondition(AnimatorConditionMode.If, 0f, "HitTrigger");
            anyHit.AddCondition(AnimatorConditionMode.Equals, i, "HitIndex");

            var done = hit.AddTransition(idleStates[0]);
            done.hasExitTime = true;
            done.exitTime = 0.78f;
            done.duration = 0.12f;
        }

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static AnimationClip ConfigureClip(string[] fbxFiles, Avatar avatar, bool loop, bool bakeXZ, string keyword)
    {
        string kw = keyword.ToLowerInvariant();
        string matched = fbxFiles.FirstOrDefault(p => Path.GetFileName(p).ToLowerInvariant().Contains(kw));
        if (string.IsNullOrEmpty(matched)) return null;

        string assetPath = matched.Replace('\\', '/');
        ModelImporter mi = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (mi != null)
        {
            bool changed = false;
            if (mi.animationType != ModelImporterAnimationType.Human)
            {
                mi.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            if (mi.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || mi.sourceAvatar != avatar)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = avatar;
                changed = true;
            }

            var clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                var c = clips[0];
                if (c.loopTime != loop || !c.lockRootRotation || !c.lockRootHeightY || c.lockRootPositionXZ != bakeXZ)
                {
                    c.loopTime = loop;
                    c.lockRootRotation = true;
                    c.lockRootHeightY = true;
                    c.lockRootPositionXZ = bakeXZ;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionY = true;
                    c.keepOriginalPositionXZ = true;
                    mi.clipAnimations = clips;
                    changed = true;
                }
            }
            if (changed) mi.SaveAndReimport();
        }

        foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (o is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }

    private static Material CreateZombieVariantMaterial(string matName, Color tintColor, Color emissionColor)
    {
        string path = $"{MatDir}/{matName}.mat";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = urpLit;
        }

        // Try to bind Yaku's extracted diffuse texture if available so clothing/skin detail shines with our biome tint!
        Texture2D diffuseTex = FindFirstYakuTexture();
        if (diffuseTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diffuseTex);
            mat.mainTexture = diffuseTex;
        }

        mat.color = tintColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tintColor);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.38f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D FindFirstYakuTexture()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Models/Yaku" });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!p.ToLowerInvariant().Contains("normal") && !p.ToLowerInvariant().Contains("spec"))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }

    private static void BuildGuardianPrefab(string prefabName, EnemyArchetype archetype, AnimatorController ctrl, Material variantMat, Material shieldMat, float scale, int maxHp)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null)
        {
            Debug.LogError("[ZombieEnemyBuilder] Missing model at " + ModelPath);
            return;
        }

        int sliceLayer = LayerMask.NameToLayer("Sliceable");
        if (sliceLayer < 0) sliceLayer = 0;

        GameObject root = new GameObject(prefabName);
        root.layer = sliceLayer;

        // Instantiate Mixamo Yaku character as visual child
        GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        modelInst.name = "YakuZombieVisual";
        modelInst.transform.SetParent(root.transform, false);
        modelInst.transform.localPosition = Vector3.zero;
        modelInst.transform.localRotation = Quaternion.identity;
        modelInst.transform.localScale = Vector3.one * scale;

        Animator anim = modelInst.GetComponent<Animator>();
        if (anim == null) anim = modelInst.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;

        // Apply stylized glowing biome tint to all SkinnedMeshRenderers on Yaku!
        foreach (SkinnedMeshRenderer smr in modelInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.gameObject.layer = sliceLayer;
            smr.updateWhenOffscreen = true;
            Material[] mats = new Material[Mathf.Max(1, smr.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = variantMat;
            smr.sharedMaterials = mats;
            smr.shadowCastingMode = ShadowCastingMode.Off;
        }

        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.radius = 0.42f * scale;
        col.height = 1.85f * scale;
        col.center = new Vector3(0f, 0.92f * scale, 0f);

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = archetype == EnemyArchetype.ShieldedHeavy ? 3.0f : 1.4f;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.useGravity = true;

        Sliceable sliceable = root.AddComponent<Sliceable>();
        sliceable.isEnemy = true;
        sliceable.canBeSliced = archetype != EnemyArchetype.ShieldedHeavy;
        sliceable.burnAwayAfterSlice = true;
        sliceable.enemyBurnDelay = 1.35f;
        sliceable.burnDuration = 0.95f;
        sliceable.crossSectionMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Materials/GlowingMaterial.mat");

        EnemyBaseAI ai = root.AddComponent<EnemyBaseAI>();
        ai.archetype = archetype;
        ai.maxHealth = maxHp;
        ai.hasShield = archetype == EnemyArchetype.ShieldedHeavy;
        ai.detectionRange = 9.2f;
        ai.verticalDetectionLimit = 5.5f;
        ai.patrolRange = 2.4f;

        // Glowing Runic Shield Dome for Armored Crypt Brute!
        if (archetype == EnemyArchetype.ShieldedHeavy)
        {
            GameObject shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shield.name = "ShieldDome";
            shield.transform.SetParent(root.transform, false);
            shield.transform.localPosition = new Vector3(0f, 1.05f * scale, 0f);
            shield.transform.localScale = Vector3.one * (2.35f * scale);
            UnityEngine.Object.DestroyImmediate(shield.GetComponent<Collider>());
            if (shieldMat != null)
            {
                var r = shield.GetComponent<MeshRenderer>();
                r.sharedMaterial = shieldMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            ai.shieldDomeObject = shield;
        }

        string outPath = $"{PrefabDir}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
#endif
