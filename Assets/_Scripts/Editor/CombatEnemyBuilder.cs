#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generates stylized watertight low-poly meshes, toon/HDR materials, reusable prefabs,
/// and populates the active scene (SmallMagicMeadow) with enemies, PlayerCombatHealth,
/// and CombatArenaManager.
/// </summary>
public static class CombatEnemyBuilder
{
    private const string MeshDir = "Assets/_Environment/EnemyMeshes";
    private const string MatDir = "Assets/_Environment/EnemyMaterials";
    private const string PrefabDir = "Assets/_Prefabs/Enemies";

    [MenuItem("Magic Game/Setup Combat & Enemies in Active Scene")]
    public static void SetupCombatInActiveScene()
    {
        EnsureDirectories();

        // 1. Create or update materials
        Material matObsidian = CreateToonMat("Mat_Enemy_ObsidianCloak",
            new Color(0.14f, 0.13f, 0.21f), new Color(0.06f, 0.05f, 0.12f),
            new Color(0.42f, 0.36f, 0.56f), new Color(1.2f, 0.3f, 0.28f), 0.55f, Color.black);

        Material matSteel = CreateToonMat("Mat_Enemy_BurnishedSteel",
            new Color(0.45f, 0.47f, 0.55f), new Color(0.18f, 0.19f, 0.28f),
            new Color(0.92f, 0.94f, 1.0f), new Color(0.9f, 0.85f, 1.0f), 0.48f, Color.black);

        Material matCrimsonGlow = CreateToonMat("Mat_Enemy_CrimsonGlow",
            new Color(0.95f, 0.15f, 0.12f), new Color(0.55f, 0.05f, 0.08f),
            Color.white, new Color(2.5f, 0.4f, 0.2f), 0.8f, new Color(4.8f, 0.55f, 0.25f));

        Material matSentinelIndigo = CreateToonMat("Mat_Enemy_SentinelIndigo",
            new Color(0.24f, 0.16f, 0.42f), new Color(0.10f, 0.06f, 0.22f),
            new Color(0.58f, 0.44f, 0.85f), new Color(1.4f, 0.55f, 1.85f), 0.62f, Color.black);

        Material matAmethystGlow = CreateToonMat("Mat_Enemy_AmethystGlow",
            new Color(0.88f, 0.25f, 0.95f), new Color(0.42f, 0.1f, 0.58f),
            Color.white, new Color(2.2f, 0.6f, 2.8f), 0.85f, new Color(4.5f, 0.85f, 5.2f));

        Material matGolemStone = CreateToonMat("Mat_Enemy_GolemStone",
            new Color(0.36f, 0.38f, 0.42f), new Color(0.16f, 0.18f, 0.26f),
            new Color(0.76f, 0.78f, 0.82f), new Color(0.35f, 0.95f, 1.35f), 0.55f, Color.black);

        Material matBronzeTrim = CreateToonMat("Mat_Enemy_BronzeTrim",
            new Color(0.62f, 0.48f, 0.28f), new Color(0.28f, 0.20f, 0.14f),
            new Color(1.0f, 0.88f, 0.62f), new Color(1.1f, 0.85f, 0.42f), 0.5f, Color.black);

        Material matAzureRune = CreateToonMat("Mat_Enemy_AzureRune",
            new Color(0.18f, 0.82f, 1.0f), new Color(0.08f, 0.35f, 0.65f),
            Color.white, new Color(0.8f, 2.2f, 3.0f), 0.9f, new Color(0.85f, 3.8f, 5.8f));

        Material matShieldBarrier = CreateShieldBarrierMat("Mat_AnimeShieldBarrier");
        Material crossSectionMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Materials/GlowingMaterial.mat");

        // 2. Build & save watertight stylized low-poly meshes
        Mesh strikerMesh = SaveMeshAsset(BuildShadowStrikerMesh(), "Enemy_ShadowStriker");
        Mesh casterMesh = SaveMeshAsset(BuildCrystalSentinelMesh(), "Enemy_CrystalSentinel");
        Mesh golemMesh = SaveMeshAsset(BuildRunicGolemMesh(), "Enemy_RunicGolem");

        // 3. Build reusable prefabs
        GameObject strikerPrefab = SaveEnemyPrefab(
            "Enemy_ShadowStriker",
            EnemyArchetype.Striker,
            strikerMesh,
            new[] { matObsidian, matSteel, matCrimsonGlow },
            crossSectionMat,
            null
        );

        GameObject casterPrefab = SaveEnemyPrefab(
            "Enemy_CrystalSentinel",
            EnemyArchetype.Caster,
            casterMesh,
            new[] { matSentinelIndigo, matBronzeTrim, matAmethystGlow },
            crossSectionMat,
            null
        );

        GameObject golemPrefab = SaveEnemyPrefab(
            "Enemy_RunicGolem",
            EnemyArchetype.ShieldedHeavy,
            golemMesh,
            new[] { matGolemStone, matBronzeTrim, matAzureRune },
            crossSectionMat,
            matShieldBarrier
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 4. Wire PlayerCombatHealth on Player
        var controller = Object.FindAnyObjectByType<Karlson2DController>();
        if (controller != null)
        {
            if (!controller.TryGetComponent<PlayerCombatHealth>(out var health))
                health = controller.gameObject.AddComponent<PlayerCombatHealth>();

            health.maxHealth = 5;
            health.captureStartAsRespawn = true;
            EditorUtility.SetDirty(controller.gameObject);
        }

        // 5. Wire CombatArenaManager & clean/place starter enemies in active scene
        var existingManager = Object.FindAnyObjectByType<CombatArenaManager>();
        GameObject managerObj = existingManager != null ? existingManager.gameObject : new GameObject("[CombatArenaManager]");
        CombatArenaManager arena = existingManager != null ? existingManager : managerObj.AddComponent<CombatArenaManager>();
        arena.strikerPrefab = strikerPrefab;
        arena.casterPrefab = casterPrefab;
        arena.shieldedHeavyPrefab = golemPrefab;
        EditorUtility.SetDirty(managerObj);

        // Remove previous starter enemies root if re-running builder
        GameObject oldRoot = GameObject.Find("CombatEnemies");
        if (oldRoot != null)
            Object.DestroyImmediate(oldRoot);

        GameObject enemiesRoot = new GameObject("CombatEnemies");

        // Curated starter encounters across SmallMagicMeadow (Central Glade, West Village, Ruined Church)
        SpawnSceneEnemy(strikerPrefab, "ShadowStriker_Glade", new Vector3(11.5f, 0.15f, 0f), -90f, enemiesRoot.transform);
        SpawnSceneEnemy(strikerPrefab, "ShadowStriker_Village", new Vector3(-13.5f, 0.15f, 0f), 90f, enemiesRoot.transform);
        SpawnSceneEnemy(casterPrefab, "CrystalSentinel_Arch", new Vector3(14.8f, 4.35f, 0f), -90f, enemiesRoot.transform);
        SpawnSceneEnemy(golemPrefab, "RunicGolem_ChurchNave", new Vector3(26.8f, 0.15f, 0f), -90f, enemiesRoot.transform);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        Debug.Log("[CombatEnemyBuilder] Created 3 low-poly enemy prefabs, wired PlayerCombatHealth & CombatArenaManager, and placed starter enemies in the active scene.");
    }

    private static void SpawnSceneEnemy(GameObject prefab, string instanceName, Vector3 pos, float rotY, Transform parent)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = instanceName;
        inst.transform.SetParent(parent, true);
        inst.transform.position = pos;
        inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
    }

    private static GameObject SaveEnemyPrefab(
        string prefabName,
        EnemyArchetype archetype,
        Mesh bodyMesh,
        Material[] bodyMats,
        Material crossSectionMat,
        Material shieldBarrierMat)
    {
        GameObject root = new GameObject(prefabName);
        int sliceLayer = LayerMask.NameToLayer("Sliceable");
        root.layer = sliceLayer >= 0 ? sliceLayer : 0;

        MeshFilter mf = root.AddComponent<MeshFilter>();
        mf.sharedMesh = bodyMesh;

        MeshRenderer mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterials = bodyMats;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        MeshCollider mc = root.AddComponent<MeshCollider>();
        mc.sharedMesh = bodyMesh;
        mc.convex = true;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = archetype == EnemyArchetype.ShieldedHeavy ? 2.4f : (archetype == EnemyArchetype.Caster ? 0.9f : 1.1f);
        rb.linearDamping = archetype == EnemyArchetype.Caster ? 1.2f : 0.4f;
        rb.angularDamping = 2.0f;
        rb.useGravity = archetype != EnemyArchetype.Caster;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        Sliceable sliceable = root.AddComponent<Sliceable>();
        sliceable.isEnemy = true;
        sliceable.canBeSliced = archetype != EnemyArchetype.ShieldedHeavy;
        sliceable.crossSectionMaterial = crossSectionMat;
        sliceable.topHalfLiftSpeed = 2.1f;
        sliceable.hangDuration = 0.26f;
        sliceable.separationImpulse = 3.2f;

        EnemyBaseAI ai = root.AddComponent<EnemyBaseAI>();
        ai.archetype = archetype;
        ai.groundMask = 1 << 7;

        switch (archetype)
        {
            case EnemyArchetype.Striker:
                ai.patrolSpeed = 2.8f;
                ai.chaseSpeed = 6.4f;
                ai.patrolRange = 5.5f;
                ai.attackRange = 4.2f;
                ai.windupDuration = 0.36f;
                ai.lungeSpeed = 17.5f;
                ai.attackCooldown = 1.25f;
                break;

            case EnemyArchetype.Caster:
                ai.patrolSpeed = 2.4f;
                ai.chaseSpeed = 4.6f;
                ai.patrolRange = 6.0f;
                ai.attackRange = 14.5f;
                ai.windupDuration = 0.62f;
                ai.projectileSpeed = 13.8f;
                ai.attackCooldown = 1.85f;
                ai.hoverBaseHeight = 2.8f;
                break;

            case EnemyArchetype.ShieldedHeavy:
                ai.patrolSpeed = 1.8f;
                ai.chaseSpeed = 3.2f;
                ai.patrolRange = 4.5f;
                ai.attackRange = 3.2f;
                ai.windupDuration = 0.56f;
                ai.attackCooldown = 1.95f;
                ai.hasShield = true;
                ai.shieldBreakStunDuration = 3.8f;

                GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dome.name = "ShieldDome";
                dome.transform.SetParent(root.transform, false);
                dome.transform.localPosition = new Vector3(0f, 1.32f, 0f);
                dome.transform.localScale = new Vector3(2.85f, 3.05f, 2.85f);
                Object.DestroyImmediate(dome.GetComponent<Collider>());
                var domeRend = dome.GetComponent<MeshRenderer>();
                domeRend.sharedMaterial = shieldBarrierMat;
                domeRend.shadowCastingMode = ShadowCastingMode.Off;
                domeRend.receiveShadows = false;
                ai.shieldDomeObject = dome;
                break;
        }

        string prefabPath = $"{PrefabDir}/{prefabName}.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    // ==================== STYLIZED LOW-POLY MESH GENERATORS (ALL FACE +Z, FEET AT Y=0) ====================

    private static Mesh BuildShadowStrikerMesh()
    {
        var b = new FacetedMeshBuilder(3);

        // Submesh 0: Obsidian Assassin Cloak, Torso & Pointed Hood
        b.AddTaperedPrism(0, new Vector3(0f, 0.02f, 0f), 0.54f, 0.34f, 0.92f, 6);        // Sweeping cloak skirt
        b.AddTaperedPrism(0, new Vector3(0f, 0.92f, 0f), 0.34f, 0.46f, 0.56f, 6);        // Broad armored chest
        b.AddBox(0, new Vector3(-0.46f, 1.38f, 0.04f), new Vector3(0.32f, 0.22f, 0.34f), Quaternion.Euler(0f, 0f, 22f));
        b.AddBox(0, new Vector3(0.46f, 1.38f, 0.04f), new Vector3(0.32f, 0.22f, 0.34f), Quaternion.Euler(0f, 0f, -22f));
        b.AddTaperedPrism(0, new Vector3(0f, 1.48f, 0.02f), 0.30f, 0.20f, 0.36f, 6);     // Hooded head
        b.AddPyramid(0, new Vector3(0f, 1.80f, -0.08f), 0.24f, 0.32f, Quaternion.Euler(-28f, 0f, 0f)); // Pointed hood tip
        b.AddBox(0, new Vector3(0f, 0.65f, -0.32f), new Vector3(0.56f, 0.95f, 0.14f), Quaternion.Euler(14f, 0f, 0f)); // Flowing back cape

        // Submesh 1: Burnished Steel Gauntlets, Belt & Katana Hilt
        b.AddBox(1, new Vector3(0f, 0.92f, 0.03f), new Vector3(0.54f, 0.14f, 0.44f), Quaternion.identity);
        b.AddBox(1, new Vector3(-0.44f, 1.05f, 0.22f), new Vector3(0.18f, 0.46f, 0.20f), Quaternion.Euler(34f, 0f, 8f));
        b.AddBox(1, new Vector3(0.44f, 1.08f, 0.28f), new Vector3(0.18f, 0.46f, 0.20f), Quaternion.Euler(52f, 0f, -8f));
        b.AddBox(1, new Vector3(0.44f, 1.04f, 0.52f), new Vector3(0.16f, 0.16f, 0.22f), Quaternion.identity); // Katana guard

        // Submesh 2: Crimson Glowing Visor & Sweeping Energy Katana Blade
        b.AddBox(2, new Vector3(0f, 1.66f, 0.25f), new Vector3(0.32f, 0.09f, 0.10f), Quaternion.identity); // Visor slit
        b.AddBox(2, new Vector3(0.44f, 1.12f, 1.18f), new Vector3(0.06f, 0.14f, 1.24f), Quaternion.Euler(-8f, 0f, 0f)); // Glowing blade

        return b.Build("Enemy_ShadowStriker");
    }

    private static Mesh BuildCrystalSentinelMesh()
    {
        var b = new FacetedMeshBuilder(3);

        // Submesh 0: Carved Pale Limestone Floating Obelisk & Wing Finials
        b.AddTaperedPrism(0, new Vector3(0f, 0.08f, 0f), 0.10f, 0.48f, 1.12f, 6);        // Pointed hovering lower spire
        b.AddTaperedPrism(0, new Vector3(0f, 1.20f, 0f), 0.48f, 0.22f, 0.68f, 6);        // Upper robe torso
        b.AddBox(0, new Vector3(-0.62f, 1.38f, -0.05f), new Vector3(0.22f, 0.82f, 0.18f), Quaternion.Euler(0f, 0f, 24f)); // Left stone wing
        b.AddBox(0, new Vector3(0.62f, 1.38f, -0.05f), new Vector3(0.22f, 0.82f, 0.18f), Quaternion.Euler(0f, 0f, -24f)); // Right stone wing
        b.AddTaperedPrism(0, new Vector3(0f, 1.88f, 0f), 0.26f, 0.06f, 0.36f, 6);        // Mitre crown tip

        // Submesh 1: Dark Metallic Halo Ring & Collar
        b.AddTaperedPrism(1, new Vector3(0f, 1.15f, 0f), 0.52f, 0.52f, 0.12f, 6);
        b.AddBox(1, new Vector3(0f, 1.72f, -0.24f), new Vector3(0.95f, 0.12f, 0.10f), Quaternion.Euler(0f, 0f, 22f));
        b.AddBox(1, new Vector3(0f, 1.72f, -0.24f), new Vector3(0.95f, 0.12f, 0.10f), Quaternion.Euler(0f, 0f, -22f));

        // Submesh 2: Radiant Amethyst Chest Crystal & Crown Eye
        b.AddOctahedron(2, new Vector3(0f, 1.35f, 0.36f), new Vector3(0.26f, 0.42f, 0.22f));
        b.AddOctahedron(2, new Vector3(0f, 1.84f, 0.24f), new Vector3(0.16f, 0.20f, 0.16f));

        return b.Build("Enemy_CrystalSentinel");
    }

    private static Mesh BuildRunicGolemMesh()
    {
        var b = new FacetedMeshBuilder(3);

        // Submesh 0: Massive Carved Stone Legs, Broad Armored Torso, Heavy Arms & Horned Helm
        b.AddBox(0, new Vector3(-0.34f, 0.42f, 0f), new Vector3(0.38f, 0.84f, 0.46f), Quaternion.identity); // Left pillar leg
        b.AddBox(0, new Vector3(0.34f, 0.42f, 0f), new Vector3(0.38f, 0.84f, 0.46f), Quaternion.identity);  // Right pillar leg
        b.AddTaperedPrism(0, new Vector3(0f, 0.82f, 0f), 0.66f, 0.92f, 1.12f, 6);                           // Huge armored chest
        b.AddBox(0, new Vector3(-0.92f, 1.35f, 0.10f), new Vector3(0.42f, 0.95f, 0.46f), Quaternion.Euler(12f, 0f, 10f)); // Left fist-arm
        b.AddBox(0, new Vector3(0.92f, 1.35f, 0.10f), new Vector3(0.42f, 0.95f, 0.46f), Quaternion.Euler(12f, 0f, -10f)); // Right fist-arm
        b.AddBox(0, new Vector3(0f, 2.15f, 0.04f), new Vector3(0.56f, 0.48f, 0.56f), Quaternion.identity);  // Helm head

        // Submesh 1: Dark Bronze Pauldrons, Belt & Horns
        b.AddBox(1, new Vector3(-0.88f, 1.88f, 0.02f), new Vector3(0.58f, 0.34f, 0.62f), Quaternion.Euler(0f, 0f, 18f));
        b.AddBox(1, new Vector3(0.88f, 1.88f, 0.02f), new Vector3(0.58f, 0.34f, 0.62f), Quaternion.Euler(0f, 0f, -18f));
        b.AddBox(1, new Vector3(0f, 0.86f, 0.04f), new Vector3(1.18f, 0.22f, 0.78f), Quaternion.identity);
        b.AddPyramid(1, new Vector3(-0.28f, 2.38f, 0.04f), 0.16f, 0.38f, Quaternion.Euler(10f, 0f, 24f));
        b.AddPyramid(1, new Vector3(0.28f, 2.38f, 0.04f), 0.16f, 0.38f, Quaternion.Euler(10f, 0f, -24f));

        // Submesh 2: Azure Runic Chest Core, Helm Visor & Fist Runes
        b.AddOctahedron(2, new Vector3(0f, 1.48f, 0.66f), new Vector3(0.32f, 0.42f, 0.18f));
        b.AddBox(2, new Vector3(0f, 2.16f, 0.34f), new Vector3(0.40f, 0.11f, 0.08f), Quaternion.identity);
        b.AddBox(2, new Vector3(-0.94f, 0.98f, 0.32f), new Vector3(0.22f, 0.22f, 0.10f), Quaternion.identity);
        b.AddBox(2, new Vector3(0.94f, 0.98f, 0.32f), new Vector3(0.22f, 0.22f, 0.10f), Quaternion.identity);

        return b.Build("Enemy_RunicGolem");
    }

    // ==================== HELPERS ====================

    private static void EnsureDirectories()
    {
        Directory.CreateDirectory(MeshDir);
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory(PrefabDir);
    }

    private static Material CreateToonMat(
        string matName,
        Color baseColor,
        Color shadowColor,
        Color highlightColor,
        Color rimColor,
        float rimStrength,
        Color emissionColor)
    {
        string path = $"{MatDir}/{matName}.mat";
        Shader shader = Shader.Find("MagicGame/StylizedLowPolyToon");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_ShadowColor")) mat.SetColor("_ShadowColor", shadowColor);
        if (mat.HasProperty("_HighlightColor")) mat.SetColor("_HighlightColor", highlightColor);
        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
        if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", rimStrength);
        if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 2.8f);
        if (mat.HasProperty("_WorldGradStrength")) mat.SetFloat("_WorldGradStrength", 0.12f);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateShieldBarrierMat(string matName)
    {
        string path = $"{MatDir}/{matName}.mat";
        Shader shader = Shader.Find("MagicGame/AnimeShieldBarrier");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.28f, 1.95f, 3.6f, 1f));
        if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", new Color(0.06f, 0.35f, 0.72f, 0.16f));
        if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 2.6f);
        if (mat.HasProperty("_LatticeScale")) mat.SetFloat("_LatticeScale", 7.5f);
        if (mat.HasProperty("_PulseSpeed")) mat.SetFloat("_PulseSpeed", 3.4f);
        if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.85f);
        if (mat.HasProperty("_HitFlash")) mat.SetFloat("_HitFlash", 0f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh SaveMeshAsset(Mesh mesh, string meshName)
    {
        string path = $"{MeshDir}/{meshName}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private sealed class FacetedMeshBuilder
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int>[] subTris;

        public FacetedMeshBuilder(int submeshCount)
        {
            subTris = new List<int>[submeshCount];
            for (int i = 0; i < submeshCount; i++)
                subTris[i] = new List<int>();
        }

        private void AddTri(int sub, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0.5f, 1f));
            subTris[sub].Add(idx);
            subTris[sub].Add(idx + 1);
            subTris[sub].Add(idx + 2);
        }

        private void AddQuad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTri(sub, a, b, c);
            AddTri(sub, a, c, d);
        }

        public void AddBox(int sub, Vector3 center, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            Vector3[] p =
            {
                center + rot * new Vector3(-h.x, -h.y, -h.z),
                center + rot * new Vector3( h.x, -h.y, -h.z),
                center + rot * new Vector3( h.x,  h.y, -h.z),
                center + rot * new Vector3(-h.x,  h.y, -h.z),
                center + rot * new Vector3(-h.x, -h.y,  h.z),
                center + rot * new Vector3( h.x, -h.y,  h.z),
                center + rot * new Vector3( h.x,  h.y,  h.z),
                center + rot * new Vector3(-h.x,  h.y,  h.z)
            };

            AddQuad(sub, p[0], p[3], p[2], p[1]); // Back
            AddQuad(sub, p[5], p[6], p[7], p[4]); // Front
            AddQuad(sub, p[4], p[7], p[3], p[0]); // Left
            AddQuad(sub, p[1], p[2], p[6], p[5]); // Right
            AddQuad(sub, p[3], p[7], p[6], p[2]); // Top
            AddQuad(sub, p[4], p[0], p[1], p[5]); // Bottom
        }

        public void AddTaperedPrism(int sub, Vector3 baseCenter, float bottomR, float topR, float height, int sides)
        {
            Vector3[] bot = new Vector3[sides];
            Vector3[] top = new Vector3[sides];
            Vector3 botCenter = baseCenter;
            Vector3 topCenter = baseCenter + Vector3.up * height;

            for (int i = 0; i < sides; i++)
            {
                float ang = (i / (float)sides) * Mathf.PI * 2f + Mathf.PI / sides;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                bot[i] = botCenter + new Vector3(c * bottomR, 0f, s * bottomR);
                top[i] = topCenter + new Vector3(c * topR, 0f, s * topR);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddQuad(sub, bot[i], top[i], top[next], bot[next]);
                AddTri(sub, topCenter, top[next], top[i]);
                AddTri(sub, botCenter, bot[i], bot[next]);
            }
        }

        public void AddPyramid(int sub, Vector3 baseCenter, float radius, float height, Quaternion rot)
        {
            Vector3 apex = baseCenter + rot * (Vector3.up * height);
            Vector3[] ring = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                ring[i] = baseCenter + rot * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }

            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                AddTri(sub, ring[i], apex, ring[next]);
            }
            AddQuad(sub, ring[0], ring[1], ring[2], ring[3]);
        }

        public void AddOctahedron(int sub, Vector3 center, Vector3 radii)
        {
            Vector3 top = center + new Vector3(0f, radii.y, 0f);
            Vector3 bot = center + new Vector3(0f, -radii.y, 0f);
            Vector3[] eq =
            {
                center + new Vector3( radii.x, 0f, 0f),
                center + new Vector3( 0f, 0f, radii.z),
                center + new Vector3(-radii.x, 0f, 0f),
                center + new Vector3( 0f, 0f, -radii.z)
            };

            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                AddTri(sub, eq[i], top, eq[next]);
                AddTri(sub, eq[next], bot, eq[i]);
            }
        }

        public Mesh Build(string meshName)
        {
            Mesh m = new Mesh { name = meshName };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = subTris.Length;
            for (int i = 0; i < subTris.Length; i++)
                m.SetTriangles(subTris[i], i);
            m.RecalculateBounds();
            return m;
        }
    }
}
#endif
