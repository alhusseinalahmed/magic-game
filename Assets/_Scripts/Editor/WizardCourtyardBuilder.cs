#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class WizardCourtyardBuilder
{
    private const string MeshDir = "Assets/_Environment/Meshes";
    private const string MatDir = "Assets/_Environment/Materials";
    private const string SourceScenePath = "Assets/Scenes/Main.unity";
    private const string TargetScenePath = "Assets/Scenes/WizardCourtyard.unity";

    [MenuItem("Magic Game/Build Golden-Hour Wizard Courtyard Scene")]
    public static void BuildCourtyardScene()
    {
        EnsureFolders();

        // 1. Generate persistent faceted low-poly mesh assets
        var meshes = GenerateAllLowPolyMeshes();

        // 2. Generate stylized golden-hour materials
        var mats = GenerateAllMaterials();

        // 3. Clone Main.unity -> WizardCourtyard.unity so Player, Camera, Volume, and Input stay wired identically
        EditorSceneManager.SaveOpenScenes();
        if (File.Exists(TargetScenePath))
            AssetDatabase.DeleteAsset(TargetScenePath);
        AssetDatabase.CopyAsset(SourceScenePath, TargetScenePath);
        AssetDatabase.Refresh();

        Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        // Remove old prototype Env cube geometry
        GameObject oldEnv = GameObject.Find("Env");
        if (oldEnv != null)
            Object.DestroyImmediate(oldEnv);

        // Remove old ProbeVolumePerSceneData if it conflicts with new bounds
        GameObject oldProbe = GameObject.Find("ProbeVolumePerSceneData");
        if (oldProbe != null)
            Object.DestroyImmediate(oldProbe);

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0) groundLayer = 0;
        int sliceableLayer = LayerMask.NameToLayer("Sliceable");
        if (sliceableLayer < 0) sliceableLayer = 0;

        Material capMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Materials/GlowingMaterial.mat");

        // 4. Configure Golden-Hour Sunset Skybox, Directional Light, Ambient & Atmospheric Fog
        ConfigureGoldenHourLighting(mats);

        // 5. Build Structured Courtyard Hierarchy
        GameObject envRoot = new GameObject("WizardCourtyard_Env");
        GameObject gameplayRoot = CreateChild(envRoot, "01_Playable_Ground");
        GameObject sliceablesRoot = CreateChild(envRoot, "02_Sliceable_Props");
        GameObject decorRoot = CreateChild(envRoot, "03_Cozy_Courtyard_Decor");
        GameObject backdropRoot = CreateChild(envRoot, "04_Backdrop_Clover_Valley");
        GameObject fgRoot = CreateChild(envRoot, "05_Foreground_Framing");
        GameObject atmoRoot = CreateChild(envRoot, "06_Atmosphere_Lights_Beams");
        atmoRoot.AddComponent<CourtyardAtmosphere>();

        // 5A. Playable Ground & 2.5D Platforming Layout (Z = 0, tuned to Karlson2DController!)
        BuildPlayableLayout(gameplayRoot, meshes, mats, groundLayer);

        // 5B. Watertight Sliceable Props (Rune Pillars, Arcane Crystals, Training Dummies, Crates)
        BuildSliceableProps(sliceablesRoot, meshes, mats, sliceableLayer, capMat);

        // 5C. Cozy Courtyard Architecture, Trees, Lanterns & Banners (Non-colliding mid-ground)
        BuildCourtyardDecor(decorRoot, atmoRoot, meshes, mats);

        // 5D. Clover-Kingdom Inspired Golden-Hour Valley & Wizard Towers Backdrop
        BuildBackdropValley(backdropRoot, meshes, mats);

        // 5E. Subtle Low-Edge Foreground Diorama Framing
        BuildForegroundFraming(fgRoot, meshes, mats);

        // 5F. Slanted Golden Sunset Sunbeams
        BuildSunbeams(atmoRoot, mats);

        // Position Player neatly at courtyard spawn
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            player.transform.position = new Vector3(0f, 0.05f, 0f);
        }

        // Frame Main Camera cleanly on spawn
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.transform.position = new Vector3(0f, 3.2f, -15.5f);
            mainCam.clearFlags = CameraClearFlags.Skybox;
            var sc = mainCam.GetComponent<SmoothCamera25D>();
            if (sc != null)
            {
                sc.baseOffset = new Vector3(0f, 2.5f, -15.5f);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, TargetScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[WizardCourtyardBuilder] Successfully built Golden-Hour scene at {TargetScenePath}");
    }

    // -------------------------------------------------------------------------
    // LIGHTING & SKYBOX
    // -------------------------------------------------------------------------
    private static void ConfigureGoldenHourLighting(Dictionary<string, Material> mats)
    {
        RenderSettings.skybox = mats["Skybox"];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.44f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.95f, 0.62f, 0.44f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.19f, 0.32f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.82f, 0.53f, 0.45f);
        RenderSettings.fogDensity = 0.0105f;

        GameObject lightsRoot = GameObject.Find("Lights");
        Light dirLight = null;
        if (lightsRoot != null)
            dirLight = lightsRoot.GetComponentInChildren<Light>();
        if (dirLight == null)
        {
            GameObject sunObj = new GameObject("GoldenHourSun");
            dirLight = sunObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
        }

        // Warm golden sunset shining from back-left so front silhouettes get rim glow & long warm shadows
        dirLight.transform.rotation = Quaternion.Euler(28f, 34f, 0f);
        dirLight.color = new Color(1.0f, 0.80f, 0.56f);
        dirLight.intensity = 2.15f;
        dirLight.shadows = LightShadows.Soft;
        RenderSettings.sun = dirLight;

        // Match skybox sun vector to -dirLight.forward (pointing toward sun)
        Vector3 toSun = -dirLight.transform.forward;
        mats["Skybox"].SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));

        // Add subtle cool-violet fill directional light from opposite angle (no shadows) so shadows never look harsh
        GameObject existingFill = GameObject.Find("TwilightSkyFill");
        if (existingFill != null) Object.DestroyImmediate(existingFill);
        GameObject fillObj = new GameObject("TwilightSkyFill");
        if (lightsRoot != null) fillObj.transform.SetParent(lightsRoot.transform);
        Light fill = fillObj.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.transform.rotation = Quaternion.Euler(35f, 205f, 0f);
        fill.color = new Color(0.58f, 0.52f, 0.92f);
        fill.intensity = 0.45f;
        fill.shadows = LightShadows.None;
    }

    // -------------------------------------------------------------------------
    // PLAYABLE 2.5D PLATFORMING LAYOUT (Z = 0, Ground Layer)
    // -------------------------------------------------------------------------
    private static void BuildPlayableLayout(
        GameObject root,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int groundLayer)
    {
        // 1. Main Courtyard Floor (X = -26 .. +26, top at Y = 0) + Deep Grounded Citadel Foundation Cliff!
        CreateGroundSlab(root, "MainCourtyard_Floor", new Vector3(0f, -1.0f, 0f), new Vector3(52f, 2.0f, 6.2f), mats["CobbleStone"], mats["MeadowGrass"], groundLayer, withGrassTrim: true);
        // Deep retaining stone foundation wall below Y=-2 so bottom of camera frame never shows empty void
        CreateVisualPrimitive(root, "Courtyard_CliffFoundation", PrimitiveType.Cube, new Vector3(0f, -6.5f, 0.4f), new Vector3(56f, 9.2f, 7.2f), Quaternion.identity, mats["MossyStone"]);
        for (float x = -22f; x <= 22f; x += 5.5f)
        {
            CreateVisualPrimitive(root, $"FoundationButtress_{x:F0}", PrimitiveType.Cube, new Vector3(x, -4.4f, -2.95f), new Vector3(1.45f, 5.2f, 0.85f), Quaternion.identity, mats["CobbleStone"]);
            CreateVisualPrimitive(root, $"FoundationCap_{x:F0}", PrimitiveType.Cube, new Vector3(x, -1.85f, -2.95f), new Vector3(1.75f, 0.32f, 1.05f), Quaternion.identity, mats["MossyStone"]);
        }

        // Stylized cobblestone stepping flagstones & mossy tufts flush on courtyard top (purely visual)
        for (float x = -22f; x <= 22f; x += 2.6f)
        {
            if (Mathf.Abs(x) < 2.6f) continue;
            float zOff = ((Mathf.Abs(Mathf.RoundToInt(x)) % 2) == 0 ? 0.55f : -0.45f);
            Material tileMat = (Mathf.Abs(Mathf.RoundToInt(x)) % 3 == 0) ? mats["MossyStone"] : mats["CobbleStone"];
            CreateVisualPrimitive(root, $"Flagstone_{x:F1}", PrimitiveType.Cube, new Vector3(x, 0.015f, zOff), new Vector3(1.65f, 0.03f, 1.35f), Quaternion.Euler(0f, (x * 7f) % 14f - 7f, 0f), tileMat);
        }

        // Decorative cobblestone stepping stones & central glowing golden magic circle on floor (visual only)
        CreateVisualPrimitive(root, "SpawnMagicCircle_Outer", PrimitiveType.Cylinder, new Vector3(0f, 0.015f, 0f), new Vector3(4.6f, 0.015f, 4.6f), Quaternion.identity, mats["RuneGoldHDR"]);
        CreateVisualPrimitive(root, "SpawnMagicCircle_Inner", PrimitiveType.Cylinder, new Vector3(0f, 0.022f, 0f), new Vector3(4.05f, 0.016f, 4.05f), Quaternion.identity, mats["CobbleStone"]);
        CreateVisualPrimitive(root, "SpawnMagicCircle_Core", PrimitiveType.Cylinder, new Vector3(0f, 0.026f, 0f), new Vector3(1.5f, 0.015f, 1.5f), Quaternion.identity, mats["RuneGoldHDR"]);
        CreateVisualPrimitive(root, "SpawnMagicCircle_Center", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(1.15f, 0.016f, 1.15f), Quaternion.identity, mats["MossyStone"]);

        // 2. LEFT WING: Crouch-Slide Low Stone Archway (clearance Y = 1.35! Standing=2.0, Slide=1.0)
        // Lintel beam from Y=1.35 to Y=2.45 (center Y=1.90, height=1.10), spanning X = -14.2 .. -10.8
        CreateGroundBox(root, "SlideArchway_TopBeam", new Vector3(-12.5f, 1.90f, 0f), new Vector3(3.8f, 1.10f, 4.4f), mats["CobbleStone"], groundLayer);
        // Archway decorative stone cap, battlements & glowing rune strip (visual)
        CreateVisualPrimitive(root, "SlideArchway_TrimTop", PrimitiveType.Cube, new Vector3(-12.5f, 2.50f, 0f), new Vector3(4.2f, 0.18f, 4.7f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualPrimitive(root, "SlideArchway_RuneStrip", PrimitiveType.Cube, new Vector3(-12.5f, 1.90f, -2.22f), new Vector3(2.4f, 0.18f, 0.08f), Quaternion.identity, mats["RuneGoldHDR"]);
        // Crenellation battlements along back of archway top
        for (int b = -1; b <= 1; b++)
            CreateVisualPrimitive(root, $"SlideArch_Merlon_{b}", PrimitiveType.Cube, new Vector3(-12.5f + b * 1.35f, 2.82f, 1.9f), new Vector3(0.75f, 0.55f, 0.65f), Quaternion.identity, mats["CobbleStone"]);
        // Visual stone support pillars at front & back edges (Z = +-1.95) so Z = 0 stays completely clear to slide under!
        CreateVisualMesh(root, "SlideArch_BackPillarL", meshes["RunePillar"], new Vector3(-14.0f, 0f, 1.95f), new Vector3(0.95f, 0.85f, 0.95f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualMesh(root, "SlideArch_BackPillarR", meshes["RunePillar"], new Vector3(-11.0f, 0f, 1.95f), new Vector3(0.95f, 0.85f, 0.95f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualMesh(root, "SlideArch_FrontPillarL", meshes["RunePillar"], new Vector3(-14.0f, 0f, -1.95f), new Vector3(0.82f, 0.85f, 0.82f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualMesh(root, "SlideArch_FrontPillarR", meshes["RunePillar"], new Vector3(-11.0f, 0f, -1.95f), new Vector3(0.82f, 0.85f, 0.82f), Quaternion.identity, mats["MossyStone"]);

        // 3. LEFT WING: Floating Rune-Stone Stepping Platforms (Y = 2.4 -> 4.6) cleanly clearing the crystal grove
        CreateFloatingRunePlatform(root, "FloatingPlatform_L1", new Vector3(-16.2f, 2.55f, 0f), new Vector3(3.8f, 0.55f, 3.6f), meshes, mats, groundLayer);
        CreateFloatingRunePlatform(root, "FloatingPlatform_L2", new Vector3(-21.8f, 4.65f, 0f), new Vector3(4.6f, 0.55f, 3.8f), meshes, mats, groundLayer);
        CreateFloatingRunePlatform(root, "FloatingPlatform_CenterHigh", new Vector3(-7.4f, 4.4f, 0f), new Vector3(4.4f, 0.55f, 3.6f), meshes, mats, groundLayer);

        // 4. RIGHT WING: Stepped Terrace + Twin Watchtower Wall-Jump Chimney (gap 4.8m -> X=12.6 and X=17.4)
        // Approach step platform at Y = 2.25
        CreateFloatingRunePlatform(root, "FloatingPlatform_R1", new Vector3(9.4f, 2.25f, 0f), new Vector3(3.6f, 0.55f, 3.6f), meshes, mats, groundLayer);

        // Floating Arcane Wall-Jump Monolith (Y = 2.4..7.2) with glowing levitation rune band & floating rock belly underneath!
        CreateGroundBox(root, "Watchtower_ChimneyWallLeft", new Vector3(12.6f, 4.8f, 0f), new Vector3(1.4f, 4.8f, 4.2f), mats["MossyStone"], groundLayer);
        CreateVisualPrimitive(root, "ChimneyWallLeft_Cap", PrimitiveType.Cube, new Vector3(12.6f, 7.28f, 0f), new Vector3(1.75f, 0.22f, 4.5f), Quaternion.identity, mats["CobbleStone"]);
        CreateVisualPrimitive(root, "ChimneyWallLeft_Rune", PrimitiveType.Cube, new Vector3(12.6f, 4.8f, -2.12f), new Vector3(0.28f, 3.2f, 0.08f), Quaternion.identity, mats["CrystalCyanHDR"]);
        CreateVisualPrimitive(root, "ChimneyWallLeft_LevitateRune", PrimitiveType.Cube, new Vector3(12.6f, 2.34f, 0f), new Vector3(1.32f, 0.14f, 4.0f), Quaternion.identity, mats["CrystalCyanHDR"]);
        CreateVisualMesh(root, "ChimneyWallLeft_FloatBelly", meshes["FloatingRock"], new Vector3(12.6f, 2.25f, 0f), new Vector3(0.85f, 0.9f, 1.75f), Quaternion.identity, mats["MossyStone"]);

        // Right solid Watchtower Base & Wall: X = 18.2..25.6 (left face at 18.2 -> chimney gap = 4.9m!), top balcony at Y = 6.6
        CreateGroundBox(root, "Watchtower_BaseTower", new Vector3(21.9f, 3.3f, 0f), new Vector3(7.4f, 6.6f, 5.2f), mats["CobbleStone"], groundLayer);
        CreateVisualPrimitive(root, "Watchtower_BalconyTrim", PrimitiveType.Cube, new Vector3(21.9f, 6.65f, 0f), new Vector3(7.9f, 0.26f, 5.6f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualPrimitive(root, "Watchtower_WallRune", PrimitiveType.Cube, new Vector3(18.18f, 3.8f, -1.0f), new Vector3(0.08f, 3.8f, 0.35f), Quaternion.identity, mats["RuneGoldHDR"]);
        // Cozy pointed wizard roof hovering above back edge of the watchtower balcony (purely visual at Z = +2.8)
        CreateVisualPrimitive(root, "Watchtower_BackTurret", PrimitiveType.Cylinder, new Vector3(23.5f, 9.6f, 2.8f), new Vector3(3.4f, 3.0f, 3.4f), Quaternion.identity, mats["CobbleStone"]);
        CreateVisualMesh(root, "Watchtower_TurretRoof", meshes["WizardTowerRoof"], new Vector3(23.5f, 12.6f, 2.8f), new Vector3(2.35f, 3.8f, 2.35f), Quaternion.identity, mats["RoofSlateBlue"]);
        CreateVisualPrimitive(root, "Watchtower_WindowGlow", PrimitiveType.Cube, new Vector3(23.5f, 9.8f, 1.15f), new Vector3(0.85f, 1.35f, 0.15f), Quaternion.identity, mats["RuneGoldHDR"]);

        // 5. Sculpted Low-Poly Cliff & Gatehouse Boundaries (pretty silhouettes + clean invisible containment colliders)
        CreateInvisibleBoundary(root, "Boundary_LeftWall", new Vector3(-26.2f, 6.0f, 0f), new Vector3(1.5f, 16.0f, 6.0f), groundLayer);
        CreateInvisibleBoundary(root, "Boundary_RightWall", new Vector3(26.2f, 8.0f, 0f), new Vector3(1.5f, 20.0f, 6.0f), groundLayer);

        // Left cozy ruined stone gatehouse tower & cliff rocks
        CreateVisualPrimitive(root, "LeftBorder_TowerShaft", PrimitiveType.Cylinder, new Vector3(-26.8f, 4.2f, 0.4f), new Vector3(3.2f, 4.2f, 3.2f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualMesh(root, "LeftBorder_TowerRoof", meshes["WizardTowerRoof"], new Vector3(-26.8f, 8.4f, 0.4f), new Vector3(2.3f, 3.6f, 2.3f), Quaternion.identity, mats["RoofTerracotta"]);
        CreateVisualPrimitive(root, "LeftBorder_Window", PrimitiveType.Cube, new Vector3(-25.2f, 5.8f, 0.4f), new Vector3(0.18f, 1.2f, 0.75f), Quaternion.identity, mats["LanternGlowHDR"]);
        CreateVisualMesh(root, "LeftBorder_CliffRock", meshes["FacetedRock"], new Vector3(-26.2f, 0.4f, -1.6f), new Vector3(2.2f, 1.8f, 1.8f), Quaternion.Euler(0f, 35f, 0f), mats["MossyStone"]);

        // Right cozy cliff boulders framing the Watchtower edge
        CreateVisualMesh(root, "RightBorder_CliffTop", meshes["FacetedRock"], new Vector3(26.8f, 7.6f, 0.5f), new Vector3(2.4f, 2.2f, 2.4f), Quaternion.Euler(0f, -25f, 0f), mats["MossyStone"]);
        CreateLowPolyPineTree(root, "RightBorder_Pine", new Vector3(26.6f, 8.8f, 0.6f), 1.05f, meshes, mats);
    }

    private static void CreateInvisibleBoundary(GameObject parent, string name, Vector3 pos, Vector3 size, int layer)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent.transform);
        obj.transform.position = pos;
        obj.layer = layer;
        BoxCollider bc = obj.AddComponent<BoxCollider>();
        bc.size = size;
    }

    private static void CreateFloatingRunePlatform(
        GameObject parent,
        string name,
        Vector3 topCenter,
        Vector3 size,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int groundLayer)
    {
        GameObject plat = new GameObject(name);
        plat.transform.SetParent(parent.transform);
        plat.transform.position = topCenter;

        // Walkable slab (top surface sits at topCenter.y)
        CreateGroundBox(plat, "Slab", new Vector3(topCenter.x, topCenter.y - size.y * 0.5f, topCenter.z), size, mats["CobbleStone"], groundLayer);

        // Glowing golden rune ring underneath + faceted low-poly floating rock belly (visual)
        CreateVisualPrimitive(plat, "RuneGlowBand", PrimitiveType.Cube, new Vector3(topCenter.x, topCenter.y - size.y - 0.05f, topCenter.z), new Vector3(size.x * 0.88f, 0.12f, size.z * 0.88f), Quaternion.identity, mats["RuneGoldHDR"]);
        CreateVisualMesh(plat, "FloatingRockBelly", meshes["FloatingRock"], new Vector3(topCenter.x, topCenter.y - size.y - 0.12f, topCenter.z), new Vector3(size.x * 0.48f, 1.15f, size.z * 0.45f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualPrimitive(plat, "GrassCap", PrimitiveType.Cube, new Vector3(topCenter.x, topCenter.y + 0.02f, topCenter.z + size.z * 0.36f), new Vector3(size.x * 0.95f, 0.14f, size.z * 0.25f), Quaternion.identity, mats["MeadowGrass"]);
    }

    // -------------------------------------------------------------------------
    // WATERTIGHT SLICEABLE PROPS (Z = 0, Sliceable Layer)
    // -------------------------------------------------------------------------
    private static void BuildSliceableProps(
        GameObject root,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int sliceableLayer,
        Material capMat)
    {
        // Central Courtyard right of spawn: Rune Pillar + Amethyst Crystal + Wooden Crates
        CreateSliceableProp(root, "Sliceable_RunePillar_CenterR", meshes["RunePillar"], new Vector3(4.8f, 0.02f, 0f), new Vector3(1.1f, 1.35f, 1.1f), Quaternion.identity, mats["CobbleStone"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_Crystal_Amethyst1", meshes["ArcaneCrystal"], new Vector3(7.1f, 0.02f, 0f), new Vector3(0.85f, 1.45f, 0.85f), Quaternion.Euler(0f, 18f, -10f), mats["CrystalAmethystHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_Crate_Stack1A", meshes["WoodenCrate"], new Vector3(3.0f, 0.55f, 0f), Vector3.one * 1.05f, Quaternion.Euler(0f, 8f, 0f), mats["TreeBarkWood"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_Crate_Stack1B", meshes["WoodenCrate"], new Vector3(3.15f, 1.62f, 0f), Vector3.one * 0.92f, Quaternion.Euler(0f, -14f, 0f), mats["TreeBarkWood"], sliceableLayer, capMat);

        // Central Courtyard left of spawn: Black Clover Training Dummy + Cyan Crystal + Rune Pillar
        CreateSliceableProp(root, "Sliceable_TrainingDummy_1", meshes["TrainingDummy"], new Vector3(-4.5f, 0.02f, 0f), Vector3.one * 1.15f, Quaternion.Euler(0f, 12f, 0f), mats["TreeBarkWood"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_Crystal_Cyan1", meshes["ArcaneCrystal"], new Vector3(-6.8f, 0.02f, 0f), new Vector3(0.95f, 1.65f, 0.95f), Quaternion.Euler(0f, -20f, 8f), mats["CrystalCyanHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_RunePillar_CenterL", meshes["RunePillar"], new Vector3(-9.0f, 0.02f, 0f), new Vector3(1.0f, 1.15f, 1.0f), Quaternion.identity, mats["MossyStone"], sliceableLayer, capMat);

        // Left Crystal Shrine Grove (beyond the slide-under archway, cleanly clear of FloatingPlatform_L1!)
        CreateSliceableProp(root, "Sliceable_GroveCrystal_1", meshes["ArcaneCrystal"], new Vector3(-19.0f, 0.02f, 0f), new Vector3(0.92f, 1.80f, 0.92f), Quaternion.Euler(0f, 10f, 14f), mats["CrystalCyanHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_GroveCrystal_2", meshes["ArcaneCrystal"], new Vector3(-20.6f, 0.02f, 0f), new Vector3(1.12f, 2.30f, 1.12f), Quaternion.Euler(0f, -15f, -4f), mats["CrystalAmethystHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_GroveCrystal_3", meshes["ArcaneCrystal"], new Vector3(-22.2f, 0.02f, 0f), new Vector3(0.85f, 1.55f, 0.85f), Quaternion.Euler(0f, 25f, -16f), mats["CrystalCyanHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_GroveDummy", meshes["TrainingDummy"], new Vector3(-21.8f, 4.68f, 0f), Vector3.one * 1.1f, Quaternion.identity, mats["TreeBarkWood"], sliceableLayer, capMat);

        // Center Floating Platform prize crystal
        CreateSliceableProp(root, "Sliceable_MidPlatCrystal", meshes["ArcaneCrystal"], new Vector3(-7.4f, 4.42f, 0f), new Vector3(0.85f, 1.45f, 0.85f), Quaternion.identity, mats["RuneGoldHDR"], sliceableLayer, capMat);

        // Upper Watchtower Balcony (Y = 6.6) — awesome spot to cleave & Aard-launch rubble down into courtyard!
        CreateSliceableProp(root, "Sliceable_TowerPillar", meshes["RunePillar"], new Vector3(20.6f, 6.65f, 0f), new Vector3(1.05f, 1.35f, 1.05f), Quaternion.identity, mats["CobbleStone"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_TowerCrystal", meshes["ArcaneCrystal"], new Vector3(23.0f, 6.65f, 0f), new Vector3(1.0f, 1.85f, 1.0f), Quaternion.Euler(0f, 0f, -12f), mats["CrystalAmethystHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_TowerCrate", meshes["WoodenCrate"], new Vector3(19.0f, 7.18f, 0f), Vector3.one * 0.95f, Quaternion.Euler(0f, 15f, 0f), mats["TreeBarkWood"], sliceableLayer, capMat);
    }

    private static void CreateSliceableProp(
        GameObject parent,
        string name,
        Mesh mesh,
        Vector3 pos,
        Vector3 scale,
        Quaternion rot,
        Material mat,
        int sliceableLayer,
        Material capMat)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent.transform);
        obj.transform.position = pos;
        obj.transform.rotation = rot;
        obj.transform.localScale = scale;
        obj.layer = sliceableLayer;

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        MeshCollider mc = obj.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        mc.convex = true;

        Sliceable sl = obj.AddComponent<Sliceable>();
        sl.canBeSliced = true;
        sl.crossSectionMaterial = capMat;
    }

    // -------------------------------------------------------------------------
    // COZY COURTYARD DECOR (Z = +2.8 .. +7.5, Non-Colliding)
    // -------------------------------------------------------------------------
    private static void BuildCourtyardDecor(
        GameObject decorRoot,
        GameObject atmoRoot,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats)
    {
        // Low cobblestone parapet wall running behind the courtyard (Z = +3.1)
        for (float x = -23f; x <= 17f; x += 4.2f)
        {
            if (Mathf.Abs(x) < 2.2f) continue; // Open central vista framing the sunset castle!
            CreateVisualPrimitive(decorRoot, $"ParapetWall_{x:F0}", PrimitiveType.Cube, new Vector3(x, 0.55f, 3.2f), new Vector3(3.6f, 1.1f, 0.7f), Quaternion.identity, mats["MossyStone"]);
            CreateVisualPrimitive(decorRoot, $"ParapetCap_{x:F0}", PrimitiveType.Cube, new Vector3(x, 1.15f, 3.2f), new Vector3(3.9f, 0.18f, 0.9f), Quaternion.identity, mats["CobbleStone"]);
        }

        // Warm Cozy Glowing Stone Lantern Posts along the courtyard!
        float[] lanternXs = { -15.5f, -9.8f, -2.6f, 2.6f, 10.6f, 19.6f };
        float[] lanternYs = { 0f, 0f, 0f, 0f, 0f, 6.65f };
        float[] lanternZs = { 2.8f, 2.8f, 2.8f, 2.8f, 2.8f, 2.2f };

        for (int i = 0; i < lanternXs.Length; i++)
        {
            CreateCozyLanternPost(decorRoot, atmoRoot, $"StoneLantern_{i}", new Vector3(lanternXs[i], lanternYs[i], lanternZs[i]), meshes, mats);
        }

        // Crimson & Gold Wizard Guild Banners flanking the central vista
        CreateGuildBanner(decorRoot, "GuildBanner_Left", new Vector3(-3.6f, 0f, 3.6f), mats);
        CreateGuildBanner(decorRoot, "GuildBanner_Right", new Vector3(3.6f, 0f, 3.6f), mats);
        CreateGuildBanner(decorRoot, "GuildBanner_Tower", new Vector3(17.5f, 6.65f, 2.6f), mats);

        // Stylized Low-Poly Pine & Golden-Oak Trees framing the courtyard
        CreateLowPolyPineTree(decorRoot, "Pine_L1", new Vector3(-21f, -0.2f, 5.2f), 1.45f, meshes, mats);
        CreateLowPolyOakTree(decorRoot, "Oak_L2", new Vector3(-14.5f, -0.2f, 6.0f), 1.35f, meshes, mats, useAutumnGold: true);
        CreateLowPolyPineTree(decorRoot, "Pine_L3", new Vector3(-8.5f, -0.3f, 7.2f), 1.25f, meshes, mats);
        CreateLowPolyOakTree(decorRoot, "Oak_R1", new Vector3(7.5f, -0.2f, 6.4f), 1.4f, meshes, mats, useAutumnGold: false);
        CreateLowPolyPineTree(decorRoot, "Pine_R2", new Vector3(14.5f, -0.3f, 6.8f), 1.55f, meshes, mats);
        CreateLowPolyOakTree(decorRoot, "Oak_R3", new Vector3(24.5f, -0.2f, 7.5f), 1.6f, meshes, mats, useAutumnGold: true);

        // Cozy Mossy Boulders scattered behind parapet
        Vector3[] rockPositions =
        {
            new Vector3(-18.5f, 0.2f, 4.2f),
            new Vector3(-5.5f, 0.1f, 4.4f),
            new Vector3(5.8f, 0.15f, 4.3f),
            new Vector3(16.2f, 0.2f, 4.5f)
        };
        for (int i = 0; i < rockPositions.Length; i++)
        {
            CreateVisualMesh(decorRoot, $"MossBoulder_{i}", meshes["FacetedRock"], rockPositions[i], Vector3.one * (1.1f + (i % 2) * 0.45f), Quaternion.Euler(0f, i * 67f, 0f), mats["MossyStone"]);
        }

        // Cozy Wizard Cottage tucked slightly behind left terrace (Z = +10.5)
        CreateCozyWizardCottage(decorRoot, "CozyWizardCottage", new Vector3(-17.5f, -0.2f, 11.5f), meshes, mats);
    }

    private static void CreateCozyLanternPost(
        GameObject decorRoot,
        GameObject atmoRoot,
        string name,
        Vector3 basePos,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats)
    {
        GameObject post = new GameObject(name);
        post.transform.SetParent(decorRoot.transform);
        post.transform.position = basePos;

        CreateVisualPrimitive(post, "Pedestal", PrimitiveType.Cube, basePos + Vector3.up * 0.25f, new Vector3(0.65f, 0.5f, 0.65f), Quaternion.identity, mats["MossyStone"]);
        CreateVisualPrimitive(post, "Shaft", PrimitiveType.Cylinder, basePos + Vector3.up * 1.35f, new Vector3(0.24f, 1.0f, 0.24f), Quaternion.identity, mats["CobbleStone"]);
        CreateVisualPrimitive(post, "LanternCore", PrimitiveType.Cube, basePos + Vector3.up * 2.55f, new Vector3(0.42f, 0.52f, 0.42f), Quaternion.identity, mats["LanternGlowHDR"]);
        CreateVisualMesh(post, "LanternRoof", meshes["WizardTowerRoof"], basePos + Vector3.up * 2.82f, new Vector3(0.48f, 0.48f, 0.48f), Quaternion.identity, mats["RoofSlateBlue"]);

        // Warm flickering URP Point Light under Atmosphere root so CourtyardAtmosphere animates it!
        GameObject lightObj = new GameObject($"{name}_Light");
        lightObj.transform.SetParent(atmoRoot.transform);
        lightObj.transform.position = basePos + new Vector3(0f, 2.55f, -0.6f);
        Light pt = lightObj.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.72f, 0.34f);
        pt.intensity = 5.5f;
        pt.range = 8.5f;
        pt.shadows = LightShadows.None;
    }

    private static void CreateGuildBanner(GameObject parent, string name, Vector3 basePos, Dictionary<string, Material> mats)
    {
        GameObject b = new GameObject(name);
        b.transform.SetParent(parent.transform);
        b.transform.position = basePos;

        CreateVisualPrimitive(b, "Pole", PrimitiveType.Cylinder, basePos + Vector3.up * 2.3f, new Vector3(0.14f, 2.3f, 0.14f), Quaternion.identity, mats["TreeBarkWood"]);
        CreateVisualPrimitive(b, "Crossbar", PrimitiveType.Cube, basePos + Vector3.up * 4.35f, new Vector3(1.15f, 0.12f, 0.14f), Quaternion.identity, mats["RuneGoldHDR"]);
        CreateVisualPrimitive(b, "Cloth", PrimitiveType.Cube, basePos + new Vector3(0f, 3.05f, -0.06f), new Vector3(0.88f, 2.45f, 0.06f), Quaternion.identity, mats["BannerCrimson"]);
        CreateVisualPrimitive(b, "GoldCrest", PrimitiveType.Cube, basePos + new Vector3(0f, 3.35f, -0.10f), new Vector3(0.32f, 0.32f, 0.05f), Quaternion.Euler(0f, 0f, 45f), mats["RuneGoldHDR"]);
    }

    private static void CreateLowPolyPineTree(GameObject parent, string name, Vector3 basePos, float scale, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject tree = new GameObject(name);
        tree.transform.SetParent(parent.transform);
        tree.transform.position = basePos;

        CreateVisualPrimitive(tree, "Trunk", PrimitiveType.Cylinder, basePos + Vector3.up * (1.2f * scale), new Vector3(0.42f * scale, 1.2f * scale, 0.42f * scale), Quaternion.identity, mats["TreeBarkWood"]);
        CreateVisualMesh(tree, "Crown", meshes["PineCrown"], basePos + Vector3.up * (1.8f * scale), Vector3.one * scale, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), mats["PineFoliage"]);
    }

    private static void CreateLowPolyOakTree(GameObject parent, string name, Vector3 basePos, float scale, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats, bool useAutumnGold)
    {
        GameObject tree = new GameObject(name);
        tree.transform.SetParent(parent.transform);
        tree.transform.position = basePos;

        CreateVisualPrimitive(tree, "Trunk", PrimitiveType.Cylinder, basePos + Vector3.up * (1.35f * scale), new Vector3(0.48f * scale, 1.35f * scale, 0.48f * scale), Quaternion.identity, mats["TreeBarkWood"]);
        Material leafMat = useAutumnGold ? mats["OakFoliageAutumn"] : mats["OakFoliageWarm"];
        CreateVisualMesh(tree, "CanopyMain", meshes["OakCrown"], basePos + Vector3.up * (3.3f * scale), Vector3.one * (1.65f * scale), Quaternion.Euler(0f, 24f, 0f), leafMat);
        CreateVisualMesh(tree, "CanopySide", meshes["OakCrown"], basePos + new Vector3(0.95f * scale, 2.75f * scale, -0.2f), Vector3.one * (1.15f * scale), Quaternion.Euler(15f, 90f, 0f), leafMat);
    }

    private static void CreateCozyWizardCottage(GameObject parent, string name, Vector3 basePos, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject c = new GameObject(name);
        c.transform.SetParent(parent.transform);
        c.transform.position = basePos;

        CreateVisualPrimitive(c, "Walls", PrimitiveType.Cube, basePos + Vector3.up * 2.1f, new Vector3(5.6f, 4.2f, 4.4f), Quaternion.identity, mats["CobbleStone"]);
        CreateVisualMesh(c, "SteepRoof", meshes["WizardTowerRoof"], basePos + Vector3.up * 4.2f, new Vector3(4.1f, 3.6f, 3.6f), Quaternion.Euler(0f, 30f, 0f), mats["RoofTerracotta"]);
        CreateVisualPrimitive(c, "WarmWindow1", PrimitiveType.Cube, basePos + new Vector3(-1.2f, 2.2f, -2.22f), new Vector3(0.9f, 1.15f, 0.12f), Quaternion.identity, mats["LanternGlowHDR"]);
        CreateVisualPrimitive(c, "WarmWindow2", PrimitiveType.Cube, basePos + new Vector3(1.2f, 2.2f, -2.22f), new Vector3(0.9f, 1.15f, 0.12f), Quaternion.identity, mats["LanternGlowHDR"]);
        CreateVisualPrimitive(c, "Chimney", PrimitiveType.Cube, basePos + new Vector3(1.6f, 5.4f, 0.4f), new Vector3(0.8f, 2.4f, 0.8f), Quaternion.identity, mats["MossyStone"]);
    }

    // -------------------------------------------------------------------------
    // CLOVER-KINGDOM INSPIRED VALLEY & WIZARD TOWERS BACKDROP (Z = +14 .. +48)
    // -------------------------------------------------------------------------
    private static void BuildBackdropValley(GameObject root, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        // Rolling meadow & twilight valley hills
        CreateVisualMesh(root, "Hill_MidLeft", meshes["HillMound"], new Vector3(-24f, -3.5f, 19f), new Vector3(18f, 7.5f, 11f), Quaternion.identity, mats["MeadowGrass"]);
        CreateVisualMesh(root, "Hill_MidRight", meshes["HillMound"], new Vector3(22f, -3.5f, 21f), new Vector3(19f, 8.2f, 11f), Quaternion.identity, mats["MeadowGrass"]);
        CreateVisualMesh(root, "Hill_CenterValley", meshes["HillMound"], new Vector3(0f, -4.5f, 26f), new Vector3(28f, 6.8f, 13f), Quaternion.identity, mats["PineFoliage"]);
        CreateVisualMesh(root, "Mountain_FarLeft", meshes["HillMound"], new Vector3(-34f, -5.0f, 44f), new Vector3(28f, 17f, 16f), Quaternion.identity, mats["DistantHaze"]);
        CreateVisualMesh(root, "Mountain_FarRight", meshes["HillMound"], new Vector3(36f, -5.0f, 46f), new Vector3(30f, 19f, 16f), Quaternion.identity, mats["DistantHaze"]);

        // Iconic Black-Clover-style Hilltop Wizard Citadel centered in the golden sunset vista! (Z = +32)
        GameObject citadel = CreateChild(root, "CloverWizardCitadel");
        Vector3 cPos = new Vector3(-1.5f, 0.5f, 33f);
        CreateVisualMesh(citadel, "CitadelHill", meshes["HillMound"], cPos + new Vector3(0f, -4.5f, 0f), new Vector3(16f, 9.5f, 11f), Quaternion.identity, mats["DistantHaze"]);

        // Central grand wizard spire
        CreateWizardSpireTower(citadel, "GrandSpire", cPos + new Vector3(0f, 2.2f, 0f), 2.4f, 11.5f, 7.5f, meshes, mats["CobbleStone"], mats["RoofSlateBlue"], mats["LanternGlowHDR"]);
        // Flanking smaller fairytale spires
        CreateWizardSpireTower(citadel, "LeftSpire", cPos + new Vector3(-5.2f, 1.4f, 1.2f), 1.75f, 7.8f, 5.4f, meshes, mats["CobbleStone"], mats["RoofTerracotta"], mats["LanternGlowHDR"]);
        CreateWizardSpireTower(citadel, "RightSpire", cPos + new Vector3(5.6f, 1.8f, 0.8f), 1.9f, 8.8f, 5.8f, meshes, mats["CobbleStone"], mats["RoofSlateBlue"], mats["LanternGlowHDR"]);
        CreateWizardSpireTower(citadel, "FarSpire", cPos + new Vector3(2.8f, 3.0f, 3.2f), 1.5f, 9.6f, 6.4f, meshes, mats["MossyStone"], mats["RoofTerracotta"], mats["LanternGlowHDR"]);

        // Stone aqueduct / wizard bridge arches across the mid valley (Z = +20)
        for (int i = -3; i <= 3; i++)
        {
            float bx = i * 5.2f;
            CreateVisualPrimitive(root, $"AqueductPier_{i}", PrimitiveType.Cube, new Vector3(bx, -0.5f, 20.5f), new Vector3(1.4f, 7.0f, 1.6f), Quaternion.identity, mats["DistantHaze"]);
        }
        CreateVisualPrimitive(root, "AqueductDeck", PrimitiveType.Cube, new Vector3(0f, 3.1f, 20.5f), new Vector3(36f, 1.1f, 1.9f), Quaternion.identity, mats["DistantHaze"]);

        // Asymmetric distant floating arcane crystal islands drifting high in the sunset sky!
        CreateDistantFloatingIsland(root, "SkyIsland_Left", new Vector3(-22f, 16.5f, 32f), 2.35f, meshes, mats);
        CreateDistantFloatingIsland(root, "SkyIsland_Right", new Vector3(14.5f, 12.2f, 27f), 1.55f, meshes, mats);
        CreateLowPolyPineTree(root, "SkyIsland_LeftPine", new Vector3(-20.4f, 16.7f, 32f), 0.72f, meshes, mats);
    }

    private static void CreateWizardSpireTower(
        GameObject parent,
        string name,
        Vector3 basePos,
        float radius,
        float height,
        float roofHeight,
        Dictionary<string, Mesh> meshes,
        Material wallMat,
        Material roofMat,
        Material windowMat)
    {
        GameObject t = new GameObject(name);
        t.transform.SetParent(parent.transform);
        t.transform.position = basePos;

        CreateVisualPrimitive(t, "Shaft", PrimitiveType.Cylinder, basePos + Vector3.up * (height * 0.5f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), Quaternion.identity, wallMat);
        CreateVisualMesh(t, "SpireRoof", meshes["WizardTowerRoof"], basePos + Vector3.up * height, new Vector3(radius * 1.45f, roofHeight, radius * 1.45f), Quaternion.identity, roofMat);
        // Warm glowing tower windows facing camera
        CreateVisualPrimitive(t, "WindowHigh", PrimitiveType.Cube, basePos + new Vector3(0f, height * 0.78f, -radius * 0.96f), new Vector3(radius * 0.42f, radius * 0.72f, 0.2f), Quaternion.identity, windowMat);
        CreateVisualPrimitive(t, "WindowMid", PrimitiveType.Cube, basePos + new Vector3(0f, height * 0.48f, -radius * 0.96f), new Vector3(radius * 0.36f, radius * 0.58f, 0.2f), Quaternion.identity, windowMat);
    }

    private static void CreateDistantFloatingIsland(GameObject parent, string name, Vector3 pos, float scale, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject isl = new GameObject(name);
        isl.transform.SetParent(parent.transform);
        isl.transform.position = pos;

        CreateVisualMesh(isl, "RockBase", meshes["FloatingRock"], pos, new Vector3(2.4f * scale, 2.2f * scale, 1.8f * scale), Quaternion.identity, mats["DistantHaze"]);
        CreateVisualPrimitive(isl, "GrassTop", PrimitiveType.Cylinder, pos + Vector3.up * (0.15f * scale), new Vector3(3.8f * scale, 0.25f * scale, 2.8f * scale), Quaternion.identity, mats["MeadowGrass"]);
        CreateVisualMesh(isl, "CrystalBeacon", meshes["ArcaneCrystal"], pos + Vector3.up * (0.35f * scale), Vector3.one * (0.75f * scale), Quaternion.identity, mats["CrystalCyanHDR"]);
    }

    // -------------------------------------------------------------------------
    // SUBTLE FOREGROUND DIORAMA FRAMING (Below floor line so gameplay is never obscured!)
    // -------------------------------------------------------------------------
    private static void BuildForegroundFraming(GameObject root, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        CreateVisualMesh(root, "FG_CliffL", meshes["FacetedRock"], new Vector3(-15f, -2.1f, -4.4f), new Vector3(2.8f, 1.4f, 1.6f), Quaternion.Euler(0f, 22f, 0f), mats["MossyStone"]);
        CreateVisualMesh(root, "FG_CliffC", meshes["FacetedRock"], new Vector3(-2.5f, -2.3f, -4.6f), new Vector3(2.2f, 1.1f, 1.4f), Quaternion.Euler(0f, -35f, 0f), mats["MossyStone"]);
        CreateVisualMesh(root, "FG_CliffR", meshes["FacetedRock"], new Vector3(12f, -2.1f, -4.5f), new Vector3(3.1f, 1.4f, 1.6f), Quaternion.Euler(0f, 14f, 0f), mats["MossyStone"]);
    }

    // -------------------------------------------------------------------------
    // SLANTED GOLDEN-HOUR SUNBEAMS
    // -------------------------------------------------------------------------
    private static void BuildSunbeams(GameObject root, Dictionary<string, Material> mats)
    {
        float[] beamXs = { -11f, -1.5f, 8.5f, 18.5f };
        for (int i = 0; i < beamXs.Length; i++)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
            beam.name = $"GoldenSunbeam_{i}";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform);
            beam.transform.position = new Vector3(beamXs[i], 6.5f, 4.5f + (i % 2) * 2.2f);
            beam.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
            beam.transform.localScale = new Vector3(3.4f + (i % 2) * 1.4f, 18f, 1f);
            MeshRenderer mr = beam.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mats["Sunbeam"];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    // -------------------------------------------------------------------------
    // SCENE PRIMITIVE HELPERS
    // -------------------------------------------------------------------------
    private static GameObject CreateChild(GameObject parent, string name)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent.transform);
        return obj;
    }

    private static void CreateGroundBox(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, int groundLayer)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent.transform);
        obj.transform.position = pos;
        obj.transform.localScale = scale;
        obj.layer = groundLayer;
        obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void CreateGroundSlab(GameObject parent, string name, Vector3 pos, Vector3 scale, Material stoneMat, Material grassMat, int groundLayer, bool withGrassTrim)
    {
        CreateGroundBox(parent, name, pos, scale, stoneMat, groundLayer);
        if (withGrassTrim)
        {
            // Lush meadow grass strips along back & front edges of the cobblestone slab (purely visual)
            float topY = pos.y + scale.y * 0.5f;
            CreateVisualPrimitive(parent, $"{name}_BackGrass", PrimitiveType.Cube, new Vector3(pos.x, topY - 0.04f, pos.z + scale.z * 0.42f), new Vector3(scale.x, 0.22f, scale.z * 0.22f), Quaternion.identity, grassMat);
            CreateVisualPrimitive(parent, $"{name}_FrontLip", PrimitiveType.Cube, new Vector3(pos.x, topY - 0.14f, pos.z - scale.z * 0.5f), new Vector3(scale.x, 0.28f, 0.26f), Quaternion.identity, grassMat);
        }
    }

    private static void CreateVisualPrimitive(GameObject parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        obj.transform.SetParent(parent.transform);
        obj.transform.position = pos;
        obj.transform.rotation = rot;
        obj.transform.localScale = scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void CreateVisualMesh(GameObject parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent.transform);
        obj.transform.position = pos;
        obj.transform.rotation = rot;
        obj.transform.localScale = scale;
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // -------------------------------------------------------------------------
    // STYLIZED GOLDEN-HOUR MATERIALS
    // -------------------------------------------------------------------------
    private static Dictionary<string, Material> GenerateAllMaterials()
    {
        var dict = new Dictionary<string, Material>();

        Shader toon = Shader.Find("MagicGame/StylizedLowPolyToon");
        Shader sky = Shader.Find("MagicGame/GoldenHourMagicSkybox");
        Shader beam = Shader.Find("MagicGame/CozySunbeam");

        dict["Skybox"] = SaveMat("Mat_GoldenHourSkybox", sky, m =>
        {
            m.SetColor("_ZenithColor", new Color(0.14f, 0.14f, 0.36f));
            m.SetColor("_MidSkyColor", new Color(0.62f, 0.34f, 0.48f));
            m.SetColor("_HorizonColor", new Color(1.0f, 0.63f, 0.33f));
            m.SetColor("_GroundColor", new Color(0.28f, 0.20f, 0.34f));
            m.SetColor("_SunColor", new Color(3.4f, 2.2f, 1.0f));
            m.SetFloat("_SunSize", 0.072f);
            m.SetFloat("_CloudCoverage", 0.50f);
            m.SetFloat("_StarIntensity", 0.9f);
        });

        dict["Sunbeam"] = SaveMat("Mat_CozySunbeam", beam, m =>
        {
            m.SetColor("_BeamColor", new Color(1.25f, 0.82f, 0.42f, 0.12f));
            m.SetFloat("_ShimmerSpeed", 0.55f);
        });

        dict["CobbleStone"] = SaveToonMat("Mat_WarmCobbleStone", toon, new Color(0.80f, 0.74f, 0.66f), new Color(0.35f, 0.27f, 0.48f), 0.38f, Color.black);
        dict["MossyStone"] = SaveToonMat("Mat_MossyStoneDark", toon, new Color(0.54f, 0.52f, 0.58f), new Color(0.24f, 0.20f, 0.38f), 0.32f, Color.black);
        dict["MeadowGrass"] = SaveToonMat("Mat_MeadowGrass", toon, new Color(0.37f, 0.64f, 0.34f), new Color(0.18f, 0.32f, 0.38f), 0.42f, Color.black);
        dict["PineFoliage"] = SaveToonMat("Mat_PineFoliage", toon, new Color(0.22f, 0.46f, 0.34f), new Color(0.12f, 0.21f, 0.34f), 0.35f, Color.black);
        dict["OakFoliageWarm"] = SaveToonMat("Mat_OakFoliageWarm", toon, new Color(0.45f, 0.68f, 0.30f), new Color(0.22f, 0.34f, 0.35f), 0.48f, Color.black);
        dict["OakFoliageAutumn"] = SaveToonMat("Mat_OakFoliageAutumn", toon, new Color(0.88f, 0.50f, 0.24f), new Color(0.44f, 0.22f, 0.38f), 0.55f, Color.black);
        dict["TreeBarkWood"] = SaveToonMat("Mat_TreeBarkWood", toon, new Color(0.50f, 0.32f, 0.22f), new Color(0.24f, 0.16f, 0.28f), 0.28f, Color.black);
        dict["RoofSlateBlue"] = SaveToonMat("Mat_RoofSlateBlue", toon, new Color(0.22f, 0.34f, 0.68f), new Color(0.11f, 0.16f, 0.40f), 0.55f, Color.black);
        dict["RoofTerracotta"] = SaveToonMat("Mat_RoofTerracotta", toon, new Color(0.80f, 0.37f, 0.27f), new Color(0.38f, 0.18f, 0.34f), 0.45f, Color.black);
        dict["BannerCrimson"] = SaveToonMat("Mat_BannerCrimson", toon, new Color(0.68f, 0.17f, 0.25f), new Color(0.30f, 0.10f, 0.26f), 0.4f, Color.black);
        dict["DistantHaze"] = SaveToonMat("Mat_DistantCastleHaze", toon, new Color(0.46f, 0.39f, 0.56f), new Color(0.26f, 0.21f, 0.40f), 0.25f, Color.black);

        // HDR Emissive Magical Materials (glow crisply with URP ACES Bloom!)
        dict["RuneGoldHDR"] = SaveToonMat("Mat_RuneGoldHDR", toon, new Color(1.0f, 0.80f, 0.30f), new Color(0.6f, 0.35f, 0.15f), 0.5f, new Color(2.8f, 1.75f, 0.42f));
        dict["LanternGlowHDR"] = SaveToonMat("Mat_LanternGlowHDR", toon, new Color(1.0f, 0.88f, 0.55f), new Color(0.8f, 0.5f, 0.2f), 0.5f, new Color(3.6f, 2.15f, 0.58f));
        dict["CrystalCyanHDR"] = SaveToonMat("Mat_CrystalCyanHDR", toon, new Color(0.25f, 0.85f, 0.98f), new Color(0.10f, 0.38f, 0.62f), 0.85f, new Color(0.28f, 1.95f, 2.85f));
        dict["CrystalAmethystHDR"] = SaveToonMat("Mat_CrystalAmethystHDR", toon, new Color(0.75f, 0.32f, 0.95f), new Color(0.32f, 0.14f, 0.54f), 0.85f, new Color(1.85f, 0.45f, 2.65f));

        return dict;
    }

    private static Material SaveToonMat(string fileName, Shader shader, Color baseCol, Color shadowCol, float rimStrength, Color hdrEmission)
    {
        return SaveMat(fileName, shader, m =>
        {
            m.SetColor("_BaseColor", baseCol);
            m.SetColor("_ShadowColor", shadowCol);
            m.SetColor("_HighlightColor", new Color(1.0f, 0.92f, 0.80f));
            m.SetColor("_RimColor", new Color(1.15f, 0.78f, 0.40f));
            m.SetFloat("_RimStrength", rimStrength);
            m.SetColor("_EmissionColor", hdrEmission);
        });
    }

    private static Material SaveMat(string fileName, Shader shader, System.Action<Material> configure)
    {
        string path = $"{MatDir}/{fileName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            configure?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    // -------------------------------------------------------------------------
    // PROCEDURAL FACETED LOW-POLY MESHES (Flat-Shaded & Watertight!)
    // -------------------------------------------------------------------------
    private static Dictionary<string, Mesh> GenerateAllLowPolyMeshes()
    {
        var dict = new Dictionary<string, Mesh>();
        dict["RunePillar"] = SaveMesh("LowPoly_RunePillar", CreateRunePillarMesh());
        dict["ArcaneCrystal"] = SaveMesh("LowPoly_ArcaneCrystal", CreateArcaneCrystalMesh());
        dict["WoodenCrate"] = SaveMesh("LowPoly_WoodenCrate", CreateChamferedCrateMesh());
        dict["TrainingDummy"] = SaveMesh("LowPoly_TrainingDummy", CreateTrainingDummyMesh());
        dict["PineCrown"] = SaveMesh("LowPoly_PineTreeCrown", CreatePineCrownMesh());
        dict["OakCrown"] = SaveMesh("LowPoly_OakTreeCrown", CreateFacetedSphereMesh(1.0f, 1, 0.18f, 42));
        dict["FacetedRock"] = SaveMesh("LowPoly_FacetedRock", CreateFacetedSphereMesh(1.0f, 1, 0.30f, 99));
        dict["WizardTowerRoof"] = SaveMesh("LowPoly_WizardTowerRoof", CreateConeMesh(8, 1.0f, 1.0f));
        dict["FloatingRock"] = SaveMesh("LowPoly_FloatingIslandRock", CreateInvertedRockConeMesh(7, 1.0f, 1.0f));
        dict["HillMound"] = SaveMesh("LowPoly_HillMound", CreateHillMoundMesh());
        return dict;
    }

    private static Mesh SaveMesh(string name, Mesh mesh)
    {
        mesh.name = name;
        string path = $"{MeshDir}/{name}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.uv = mesh.uv;
            existing.colors = mesh.colors;
            existing.triangles = mesh.triangles;
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Watertight 8-sided ancient stone pillar with wide base & capital (slices cleanly!)
    private static Mesh CreateRunePillarMesh()
    {
        float[] heights = { 0f, 0.35f, 0.55f, 2.45f, 2.65f, 3.0f };
        float[] radii = { 0.72f, 0.72f, 0.50f, 0.46f, 0.68f, 0.68f };
        return CreateLatheMesh(8, heights, radii, capBottom: true, capTop: true);
    }

    // Watertight 6-sided faceted pointed arcane crystal spire
    private static Mesh CreateArcaneCrystalMesh()
    {
        float[] heights = { 0f, 0.25f, 1.75f, 2.55f };
        float[] radii = { 0.42f, 0.56f, 0.44f, 0.001f };
        return CreateLatheMesh(6, heights, radii, capBottom: true, capTop: false);
    }

    // Watertight chamfered crate (octagonal beveled box)
    private static Mesh CreateChamferedCrateMesh()
    {
        float[] heights = { -0.5f, -0.42f, 0.42f, 0.5f };
        float[] radii = { 0.58f, 0.68f, 0.68f, 0.58f };
        return CreateLatheMesh(4, heights, radii, capBottom: true, capTop: true, angleOffsetRad: Mathf.PI * 0.25f);
    }

    // Watertight stylized Black Clover wooden training dummy post (single closed hull for crisp MeshSlicer cuts!)
    private static Mesh CreateTrainingDummyMesh()
    {
        float[] heights = { 0f, 0.25f, 0.35f, 1.15f, 1.25f, 1.65f, 1.75f, 2.15f, 2.3f };
        float[] radii = { 0.48f, 0.48f, 0.22f, 0.24f, 0.54f, 0.58f, 0.24f, 0.36f, 0.24f };
        return CreateLatheMesh(6, heights, radii, capBottom: true, capTop: true);
    }

    // 3-tier stylized low-poly pine tree foliage
    private static Mesh CreatePineCrownMesh()
    {
        float[] heights = { 0f, 1.55f, 1.15f, 2.75f, 2.35f, 4.15f };
        float[] radii = { 1.45f, 0.35f, 1.15f, 0.28f, 0.85f, 0.001f };
        return CreateLatheMesh(7, heights, radii, capBottom: true, capTop: false);
    }

    private static Mesh CreateConeMesh(int sides, float radius, float height)
    {
        float[] heights = { 0f, height };
        float[] radii = { radius, 0.001f };
        return CreateLatheMesh(sides, heights, radii, capBottom: true, capTop: false);
    }

    private static Mesh CreateInvertedRockConeMesh(int sides, float radius, float depth)
    {
        float[] heights = { -depth, -depth * 0.45f, 0f };
        float[] radii = { 0.001f, radius * 0.72f, radius };
        return CreateLatheMesh(sides, heights, radii, capBottom: false, capTop: true);
    }

    private static Mesh CreateHillMoundMesh()
    {
        float[] heights = { 0f, 0.48f, 0.86f, 1.0f };
        float[] radii = { 1.0f, 0.78f, 0.42f, 0.001f };
        return CreateLatheMesh(9, heights, radii, capBottom: true, capTop: false);
    }

    private static Mesh CreateLatheMesh(int sides, float[] heights, float[] radii, bool capBottom, bool capTop, float angleOffsetRad = 0f)
    {
        var rawVerts = new List<Vector3>();
        var rawTris = new List<int>();

        int ringCount = heights.Length;
        for (int r = 0; r < ringCount; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                float ang = angleOffsetRad + (s / (float)sides) * Mathf.PI * 2f;
                rawVerts.Add(new Vector3(Mathf.Cos(ang) * radii[r], heights[r], Mathf.Sin(ang) * radii[r]));
            }
        }

        for (int r = 0; r < ringCount - 1; r++)
        {
            int rowA = r * sides;
            int rowB = (r + 1) * sides;
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                int a0 = rowA + s;
                int a1 = rowA + next;
                int b0 = rowB + s;
                int b1 = rowB + next;

                rawTris.Add(a0); rawTris.Add(b0); rawTris.Add(a1);
                rawTris.Add(a1); rawTris.Add(b0); rawTris.Add(b1);
            }
        }

        if (capBottom)
        {
            int centerIdx = rawVerts.Count;
            rawVerts.Add(new Vector3(0f, heights[0], 0f));
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                rawTris.Add(centerIdx); rawTris.Add(s); rawTris.Add(next);
            }
        }

        if (capTop)
        {
            int topRow = (ringCount - 1) * sides;
            int centerIdx = rawVerts.Count;
            rawVerts.Add(new Vector3(0f, heights[ringCount - 1], 0f));
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                rawTris.Add(centerIdx); rawTris.Add(topRow + next); rawTris.Add(topRow + s);
            }
        }

        return BuildFlatShadedMesh(rawVerts, rawTris);
    }

    // Faceted low-poly jittered icosahedron for stylized rocks & cozy tree canopies
    private static Mesh CreateFacetedSphereMesh(float radius, int subdivisions, float jitter, int seed)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var verts = new List<Vector3>
        {
            new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
            new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
            new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
            new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
            new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
            new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
        };

        var tris = new List<int>
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        for (int s = 0; s < subdivisions; s++)
        {
            var midCache = new Dictionary<long, int>();
            var newTris = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = GetMidPoint(a, b, verts, midCache);
                int bc = GetMidPoint(b, c, verts, midCache);
                int ca = GetMidPoint(c, a, verts, midCache);

                newTris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            tris = newTris;
        }

        var rng = new System.Random(seed);
        for (int i = 0; i < verts.Count; i++)
        {
            float r = radius * (1f + (float)(rng.NextDouble() * 2.0 - 1.0) * jitter);
            verts[i] = verts[i] * r;
        }

        return BuildFlatShadedMesh(verts, tris);
    }

    private static int GetMidPoint(int i1, int i2, List<Vector3> verts, Dictionary<long, int> cache)
    {
        long key = ((long)Mathf.Min(i1, i2) << 32) + Mathf.Max(i1, i2);
        if (cache.TryGetValue(key, out int idx)) return idx;
        Vector3 mid = (verts[i1] + verts[i2]).normalized;
        idx = verts.Count;
        verts.Add(mid);
        cache[key] = idx;
        return idx;
    }

    private static Mesh BuildFlatShadedMesh(List<Vector3> rawVerts, List<int> rawTris)
    {
        int count = rawTris.Count;
        Vector3[] verts = new Vector3[count];
        Vector3[] norms = new Vector3[count];
        Vector2[] uvs = new Vector2[count];
        Color[] cols = new Color[count];
        int[] tris = new int[count];

        for (int i = 0; i < count; i += 3)
        {
            Vector3 v0 = rawVerts[rawTris[i]];
            Vector3 v1 = rawVerts[rawTris[i + 1]];
            Vector3 v2 = rawVerts[rawTris[i + 2]];

            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0).normalized;
            if (n.sqrMagnitude < 0.0001f) n = Vector3.up;

            // Subtle per-facet brightness variation for crisp hand-crafted low-poly charm
            float facetShade = 0.93f + 0.14f * Mathf.Abs(Mathf.Sin(v0.x * 12.3f + v1.y * 7.1f + v2.z * 5.7f));
            Color c = new Color(facetShade, facetShade, facetShade, 1f);

            verts[i] = v0; verts[i + 1] = v1; verts[i + 2] = v2;
            norms[i] = n; norms[i + 1] = n; norms[i + 2] = n;
            uvs[i] = new Vector2(0f, 0f); uvs[i + 1] = new Vector2(1f, 0f); uvs[i + 2] = new Vector2(0.5f, 1f);
            cols[i] = c; cols[i + 1] = c; cols[i + 2] = c;
            tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
        }

        Mesh mesh = new Mesh();
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Environment"))
            AssetDatabase.CreateFolder("Assets", "_Environment");
        if (!AssetDatabase.IsValidFolder(MeshDir))
            AssetDatabase.CreateFolder("Assets/_Environment", "Meshes");
        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/_Environment", "Materials");
    }
}
#endif
