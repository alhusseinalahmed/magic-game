#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MagicGame.Mining;

/// <summary>
/// Transforms Assets/Scenes/SmallMagicMeadow.unity cleanly into the Playable Casual Mining Game:
///   - Splits Meadow_PlayableFloor around the glowing 6m-wide Mine Entrance Shaft (X = 0..6, Z = -2..+2)
///   - Clears stray clutter directly over the Forge, Auto-Sell Pad, and Mine Entrance
///   - Cleans Player components (removes scrapped UnarmedCombatController, attaches MiningToolController, disables Idle Slow-Mo)
///   - Disables surface wave arena & cleans starter surface enemies (moved underground into Treasure Vaults!)
///   - Adds [MiningSystems] with MineWorldGrid, MiningProgressionManager, SurfaceMiningHub, and MiningHUDAndShopUI
///   - Runs PlayerAnimatorUpgrader to strip scrapped boxing states from Player.controller
/// </summary>
public static class MiningSceneSetup
{
    private const string ScenePath = "Assets/Scenes/SmallMagicMeadow.unity";

    [MenuItem("Magic Game/Setup Casual Mining Game in SmallMagicMeadow")]
    public static void SetupMiningScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0) groundLayer = 0;

        // 1. Clean Animator Controller (wire Randomized Mixamo Pickaxe swings!) & Build Mixamo Zombie Vault Guardians!
        PlayerAnimatorUpgrader.UpgradePlayerAnimator();
        ZombieEnemyBuilder.BuildAllZombieGuardians();

        // 2. Carve the 6m Mine Entrance Shaft (X = 0..6) cleanly out of Meadow_PlayableFloor
        CarveMineEntranceInMeadowFloor(groundLayer);

        // 3. Remove stray sliceable props & trim foreground grass hanging past Z = -0.92 over the cross-section!
        ClearPropsNearMiningHub();
        TrimForegroundGrassForCutaway();

        // 4. Disable surface wave spawner & clean starter surface enemies
        var arena = Object.FindAnyObjectByType<CombatArenaManager>();
        if (arena != null)
        {
            arena.enableWaveArena = false;
            EditorUtility.SetDirty(arena);
        }
        foreach (var enemy in Object.FindObjectsByType<EnemyBaseAI>())
        {
            if (enemy != null && enemy.transform.position.y > -2f)
                Object.DestroyImmediate(enemy.gameObject);
        }

        // 5. Configure Player (Position right between Upgrade Forge & Auto-Sell Pad, facing the Mine Entrance!)
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            player.transform.position = new Vector3(-5.2f, 0.08f, 0f);

            // Remove any missing scripts (e.g. deleted UnarmedCombatController!) cleanly
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(player);

            var ctrl = player.GetComponent<Karlson2DController>();
            if (ctrl != null)
            {
                ctrl.enableIdleSlowMo = false;
                ctrl.flightMaxMana = 2.8f;
                ctrl.flightGroundRegenRate = 6.0f;
                ctrl.flightUndergroundGroundRegen = 0.55f;
                EditorUtility.SetDirty(ctrl);
            }

            var health = player.GetComponent<PlayerCombatHealth>();
            if (health != null)
            {
                health.respawnPosition = new Vector3(-2.8f, 0.35f, 0f);
                health.captureStartAsRespawn = false;
                EditorUtility.SetDirty(health);
            }

            var spellMgr = player.GetComponent<SpellManager>();
            if (spellMgr != null)
            {
                spellMgr.showHotbarHUD = false;
                EditorUtility.SetDirty(spellMgr);
            }

            if (player.GetComponent<MiningToolController>() == null)
                player.AddComponent<MiningToolController>();

            EditorUtility.SetDirty(player);
        }

        // 6. Position Camera cleanly framing Forge + Auto-Sell Pad + Mine Shaft
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.transform.position = new Vector3(-2.5f, 2.8f, -15.5f);
            var sc = mainCam.GetComponent<SmoothCamera25D>();
            if (sc != null)
            {
                sc.baseOffset = new Vector3(0f, 2.1f, -15.2f);
                sc.clampToBounds = false;
                EditorUtility.SetDirty(sc);
            }
        }

        // 7. Create/Refresh [MiningSystems] Root with all core managers & enemy prefabs wired
        GameObject existingSystems = GameObject.Find("[MiningSystems]");
        if (existingSystems != null)
            Object.DestroyImmediate(existingSystems);

        GameObject systemsRoot = new GameObject("[MiningSystems]");
        systemsRoot.AddComponent<MiningProgressionManager>();

        var grid = systemsRoot.AddComponent<MineWorldGrid>();
        grid.gridWidth = 56;
        grid.gridDepth = 84;
        grid.blockSize = 1.5f;
        grid.originX = -42f;
        grid.topY = 0f;
        grid.chunkSize = 12;
        grid.shaftMinX = 28;
        grid.shaftMaxX = 31;
        grid.customMineBlockMaterial = GetOrCreateCozyMineBlockMaterial();
        grid.strikerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Prefabs/Enemies/Enemy_ShadowStriker.prefab");
        grid.casterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Prefabs/Enemies/Enemy_CrystalSentinel.prefab");
        grid.shieldedHeavyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Prefabs/Enemies/Enemy_RunicGolem.prefab");

        // 8. Place authentic Kenney Fantasy Town & Ultimate Stylized Nature medieval village props!
        BuildCozyMedievalImportedVillageProps();

        var hub = systemsRoot.AddComponent<SurfaceMiningHub>();
        hub.sellPadPos = new Vector3(-2.8f, 0f, 0f);
        hub.forgePos = new Vector3(-8.5f, 0f, 0f);
        hub.shaftCenterPos = new Vector3(3.0f, 0f, 0f);

        systemsRoot.AddComponent<MiningHUDAndShopUI>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[MiningSceneSetup] Successfully configured SmallMagicMeadow.unity for Casual Arcane Mining!");
    }

    private static void CarveMineEntranceInMeadowFloor(int groundLayer)
    {
        GameObject playableRoot = GameObject.Find("01_Playable_Meadow_And_Platforms");
        if (playableRoot == null) return;

        // Remove old uncut floor OR previous split pieces so re-running is 100% idempotent!
        string[] toRemove =
        {
            "Meadow_PlayableFloor",
            "Meadow_Floor_West",
            "Meadow_Floor_East",
            "Meadow_Floor_ShaftBackSkirt",
            "Meadow_Floor_ShaftFrontSkirt",
            "DirtPath_Center"
        };

        Material grassMat = GetOrCreateLushTurfMaterial();

        foreach (string name in toRemove)
        {
            Transform t = playableRoot.transform.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        // West & East lush green turf crust slabs: thin 0.34m grass cap at Y = 0 .. -0.34 so chunky brown earth blocks meet the turf cleanly!
        CreateFloorSlab(playableRoot.transform, "Meadow_Floor_West",
            new Vector3(-30f, -0.17f, 18.425f), new Vector3(60f, 0.34f, 39.15f), grassMat, groundLayer);

        CreateFloorSlab(playableRoot.transform, "Meadow_Floor_East",
            new Vector3(35f, -0.17f, 18.425f), new Vector3(58f, 0.34f, 39.15f), grassMat, groundLayer);

        // Background meadow strip behind the shaft (X = 0..6, Z = +1.3 .. +38) so distant green hills stay lush!
        CreateFloorSlab(playableRoot.transform, "Meadow_Floor_ShaftBackSkirt",
            new Vector3(3f, -0.17f, 19.65f), new Vector3(6f, 0.34f, 36.7f), grassMat, groundLayer);
    }

    private static Material GetOrCreateLushTurfMaterial()
    {
        const string matPath = "Assets/_Environment/MeadowMaterials/MeadowTurfCrust.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (existing != null) return existing;

        Shader s = Shader.Find("MagicGame/StylizedLowPolyToon");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(s);
        Color lushGreen = new Color(0.28f, 0.68f, 0.20f, 1f);
        m.color = lushGreen;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", lushGreen);
        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.18f, 0.44f, 0.18f, 1f));
        if (m.HasProperty("_RimStrength")) m.SetFloat("_RimStrength", 0.12f);
        AssetDatabase.CreateAsset(m, matPath);
        return m;
    }

    /// <summary>
    /// Creates the world-space hand-painted Cozy Medieval Mine Block material wired directly to
    /// Quaternius's T_Noise_Terrain, T_UnevenBrick_BaseColor, and T_UnevenBrick_Normal textures!
    /// </summary>
    private static Material GetOrCreateCozyMineBlockMaterial()
    {
        const string matPath = "Assets/_Environment/MeadowMaterials/CozyMedievalMineBlock.mat";
        const string texRoot = "Assets/_Models/Quaternius Medieval Village MegaKit/Textures";

        string earthPath = $"{texRoot}/T_Noise_Terrain.png";
        string stonePath = $"{texRoot}/T_UnevenBrick_BaseColor.png";
        string normalPath = $"{texRoot}/Normals Godot-Unity/T_UnevenBrick_Normal.png";

        // Ensure normal map is properly imported as NormalMap for crisp 3D stone lighting
        TextureImporter nImp = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (nImp != null && nImp.textureType != TextureImporterType.NormalMap)
        {
            nImp.textureType = TextureImporterType.NormalMap;
            nImp.SaveAndReimport();
        }

        Shader shader = Shader.Find("MagicGame/CozyMedievalMineBlock") ?? Shader.Find("MagicGame/StylizedLowPolyToon");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = shader;
        }

        Texture2D earthTex = AssetDatabase.LoadAssetAtPath<Texture2D>(earthPath);
        Texture2D stoneTex = AssetDatabase.LoadAssetAtPath<Texture2D>(stonePath);
        Texture2D bumpTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

        if (earthTex != null && mat.HasProperty("_EarthTex")) mat.SetTexture("_EarthTex", earthTex);
        if (stoneTex != null && mat.HasProperty("_StoneTex")) mat.SetTexture("_StoneTex", stoneTex);
        if (bumpTex != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", bumpTex);
        if (mat.HasProperty("_TexScale")) mat.SetFloat("_TexScale", 0.28f);
        if (mat.HasProperty("_TexContrast")) mat.SetFloat("_TexContrast", 0.82f);
        if (mat.HasProperty("_BumpStrength")) mat.SetFloat("_BumpStrength", 0.72f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Dresses the sunlit Surface Mining Hub with authentic CC0 Kenney Fantasy Town & Ultimate Stylized Nature models
    /// (medieval market stall, wooden ore cart, stone chimney, timber fences, stylized boulders, blooming bushes & trees!).
    /// </summary>
    private static void BuildCozyMedievalImportedVillageProps()
    {
        GameObject envRoot = GameObject.Find("SmallMagicMeadow_Env");
        if (envRoot == null) return;

        Transform existing = envRoot.transform.Find("08_CozyMedieval_ImportedProps");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        GameObject root = new GameObject("08_CozyMedieval_ImportedProps");
        root.transform.SetParent(envRoot.transform, false);

        const string kenney = "Assets/_Models/kenney_fantasy_town/kenney_fantasy-town-kit_2.0/Models/FBX format";
        const string nature = "Assets/_Models/Ultimate Stylized Nature/Ultimate Stylized Nature - May 2022/FBX";

        // 1. Cozy Kenney Ore Cart right at the Auto-Sell Pad!
        PlaceModel(root.transform, $"{kenney}/cart-high.fbx", "Kenney_OreCart", new Vector3(-2.8f, 0.16f, 1.35f), Quaternion.Euler(0f, 165f, 0f), 1.35f);

        // 2. Cozy Kenney Red Market Stall beside the Forge (acts as the village trading booth!)
        PlaceModel(root.transform, $"{kenney}/stall-red.fbx", "Kenney_ForgeMarketStall", new Vector3(-13.0f, 0f, 2.3f), Quaternion.Euler(0f, 12f, 0f), 1.75f);
        PlaceModel(root.transform, $"{kenney}/stall-green.fbx", "Kenney_SupplyStall", new Vector3(11.4f, 0f, 2.5f), Quaternion.Euler(0f, -15f, 0f), 1.65f);

        // 3. Cozy Kenney Wooden Fences & Gate along the meadow lane
        for (int i = 0; i < 4; i++)
            PlaceModel(root.transform, $"{kenney}/fence.fbx", $"Kenney_FenceWest_{i}", new Vector3(-20.5f + i * 2.1f, 0f, 2.7f), Quaternion.identity, 2.1f);
        PlaceModel(root.transform, $"{kenney}/fence-gate.fbx", "Kenney_FenceGate", new Vector3(-10.8f, 0f, 2.95f), Quaternion.identity, 2.0f);
        for (int i = 0; i < 3; i++)
            PlaceModel(root.transform, $"{kenney}/fence.fbx", $"Kenney_FenceEast_{i}", new Vector3(14.5f + i * 2.1f, 0f, 2.8f), Quaternion.identity, 2.1f);

        // 4. Cozy Kenney Streetlamps (grounded cleanly at Y = 0!) & Stylized Boulders flanking the Mine Shaft & Waystone!
        PlaceModel(root.transform, $"{kenney}/lantern.fbx", "Kenney_StreetLampWest", new Vector3(-5.5f, 0f, 2.35f), Quaternion.identity, 1.85f);
        PlaceModel(root.transform, $"{kenney}/lantern.fbx", "Kenney_StreetLampEast", new Vector3(10.6f, 0f, 2.35f), Quaternion.identity, 1.85f);
        PlaceModel(root.transform, $"{kenney}/rock-large.fbx", "Kenney_BoulderL", new Vector3(-1.05f, 0f, 1.85f), Quaternion.Euler(0f, 25f, 0f), 1.35f);
        PlaceModel(root.transform, $"{kenney}/rock-wide.fbx", "Kenney_BoulderR", new Vector3(6.8f, 0f, 1.95f), Quaternion.Euler(0f, -35f, 0f), 1.45f);
        PlaceModel(root.transform, $"{kenney}/rock-small.fbx", "Kenney_BoulderWaystone", new Vector3(9.1f, 0f, 1.75f), Quaternion.Euler(0f, 50f, 0f), 1.35f);

        // 5. Lush Ultimate Stylized Nature Blooming Bushes framing the village cleanly (shadow-free for high FPS!)
        PlaceModel(root.transform, $"{nature}/Bush_Flowers.fbx", "Nature_FlowerBush1", new Vector3(-11.2f, 0f, 2.1f), Quaternion.Euler(0f, 30f, 0f), 0.55f);
        PlaceModel(root.transform, $"{nature}/Bush_Large_Flowers.fbx", "Nature_FlowerBush2", new Vector3(-5.8f, 0f, 2.5f), Quaternion.Euler(0f, -20f, 0f), 0.48f);
        PlaceModel(root.transform, $"{nature}/Bush_Flowers.fbx", "Nature_FlowerBush3", new Vector3(9.6f, 0f, 2.2f), Quaternion.Euler(0f, 65f, 0f), 0.55f);
    }

    private static void PlaceModel(Transform parent, string assetPath, string objName, Vector3 pos, Quaternion rot, float uniformScale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null) return;

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = objName;
        inst.transform.SetParent(parent, false);
        inst.transform.position = pos;
        inst.transform.rotation = rot;
        inst.transform.localScale = Vector3.one * uniformScale;

        // Strip colliders & disable shadow casting on decorative background props for silky-smooth FPS!
        foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        foreach (MeshRenderer r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        GameObjectUtility.SetStaticEditorFlags(inst, StaticEditorFlags.BatchingStatic);
    }

    private static void CreateFloorSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, int layer)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.layer = layer;
        if (mat != null)
        {
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
        }
    }

    private static void ClearPropsNearMiningHub()
    {
        GameObject propsRoot = GameObject.Find("03_Sliceable_Limestone_And_Props");
        if (propsRoot != null)
        {
            for (int i = propsRoot.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = propsRoot.transform.GetChild(i);
                if (c.position.x >= -11.5f && c.position.x <= 8.5f)
                    Object.DestroyImmediate(c.gameObject);
            }
        }
    }

    /// <summary>
    /// Removes grass & flower triangles extending into Z < -0.90 (and inside the shaft opening X = 0..6, Z < 1.2)
    /// so zero blades ever float in mid-air in front of the 2.5D cross-section dirt wall!
    /// </summary>
    private static void TrimForegroundGrassForCutaway()
    {
        GameObject grassRoot = GameObject.Find("04_Slender_Reactive_Grass_And_Flowers");
        if (grassRoot == null) return;

        const string outDir = "Assets/_Environment/MeadowMeshes";
        MeshFilter[] filters = grassRoot.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in filters)
        {
            Mesh src = mf.sharedMesh;
            if (src == null) continue;

            Transform tf = mf.transform;
            Vector3[] verts = src.vertices;
            int[] tris = src.triangles;
            var keptTris = new System.Collections.Generic.List<int>(tris.Length);

            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 w0 = tf.TransformPoint(verts[tris[i]]);
                Vector3 w1 = tf.TransformPoint(verts[tris[i + 1]]);
                Vector3 w2 = tf.TransformPoint(verts[tris[i + 2]]);
                Vector3 c = (w0 + w1 + w2) / 3f;

                // Strip blades protruding in front of the cutaway cliff (Z < -0.88) OR inside the open mine mouth!
                if (c.z < -0.88f) continue;
                if (c.x > -0.15f && c.x < 6.15f && c.z < 1.35f) continue;

                keptTris.Add(tris[i]);
                keptTris.Add(tris[i + 1]);
                keptTris.Add(tris[i + 2]);
            }

            if (keptTris.Count == tris.Length) continue;

            Mesh copy = Object.Instantiate(src);
            copy.name = src.name + "_Cutaway";
            copy.SetTriangles(keptTris, 0);
            copy.RecalculateBounds();

            string assetPath = $"{outDir}/{mf.gameObject.name}_Cutaway.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(copy, assetPath);
            mf.sharedMesh = copy;
            EditorUtility.SetDirty(mf);
        }
    }
}
#endif
