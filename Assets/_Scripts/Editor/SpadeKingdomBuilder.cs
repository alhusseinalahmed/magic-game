#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class SpadeKingdomBuilder
{
    private const string MeshDir = "Assets/_Environment/SpadeMeshes";
    private const string MatDir = "Assets/_Environment/SpadeMaterials";
    private const string SourceScenePath = "Assets/Scenes/Main.unity";
    private const string TargetScenePath = "Assets/Scenes/SpadeKingdomRamparts.unity";

    [MenuItem("Magic Game/Build Spade Kingdom Gothic Ramparts Scene")]
    public static void BuildSpadeScene()
    {
        EnsureFolders();

        var meshes = GenerateAllGothicMeshes();
        var mats = GenerateAllSpadeMaterials();

        // Clone Main.unity -> SpadeKingdomRamparts.unity so Player, Camera, Volume, Input stay wired identically
        EditorSceneManager.SaveOpenScenes();
        if (File.Exists(TargetScenePath))
            AssetDatabase.DeleteAsset(TargetScenePath);
        AssetDatabase.CopyAsset(SourceScenePath, TargetScenePath);
        AssetDatabase.Refresh();

        Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        GameObject oldEnv = GameObject.Find("Env");
        if (oldEnv != null) Object.DestroyImmediate(oldEnv);
        GameObject oldProbe = GameObject.Find("ProbeVolumePerSceneData");
        if (oldProbe != null) Object.DestroyImmediate(oldProbe);

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0) groundLayer = 0;
        int sliceableLayer = LayerMask.NameToLayer("Sliceable");
        if (sliceableLayer < 0) sliceableLayer = 0;

        Material capMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Materials/GlowingMaterial.mat");

        ConfigureSpadeDuskLighting(mats);

        GameObject envRoot = new GameObject("SpadeKingdom_Env");
        GameObject gameplayRoot = CreateChild(envRoot, "01_Playable_Castle_Ramparts");
        GameObject sliceablesRoot = CreateChild(envRoot, "02_Sliceable_Gothic_Props");
        GameObject decorRoot = CreateChild(envRoot, "03_Gothic_Battlements_Braziers");
        GameObject backdropRoot = CreateChild(envRoot, "04_Backdrop_Spade_Citadel");
        GameObject atmoRoot = CreateChild(envRoot, "05_Spade_Atmosphere_Lights");
        atmoRoot.AddComponent<SpadeAtmosphere>();

        BuildPlayableRamparts(gameplayRoot, meshes, mats, groundLayer);
        BuildSliceableGothicProps(sliceablesRoot, meshes, mats, sliceableLayer, capMat);
        BuildGothicDecorAndBraziers(decorRoot, atmoRoot, meshes, mats);
        BuildSpadeCitadelBackdrop(backdropRoot, meshes, mats);
        BuildDuskLightShafts(atmoRoot, mats);

        GameObject player = GameObject.Find("Player");
        if (player != null)
            player.transform.position = new Vector3(0f, 0.05f, 0f);

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.transform.position = new Vector3(0f, 3.2f, -15.5f);
            mainCam.clearFlags = CameraClearFlags.Skybox;
            var sc = mainCam.GetComponent<SmoothCamera25D>();
            if (sc != null)
                sc.baseOffset = new Vector3(0f, 2.5f, -15.5f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, TargetScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[SpadeKingdomBuilder] Built Spade Kingdom Gothic Ramparts at {TargetScenePath}");
    }

    // -------------------------------------------------------------------------
    // SPADE KINGDOM CRIMSON-GOLD DUSK OVER FROZEN PEAKS LIGHTING
    // -------------------------------------------------------------------------
    private static void ConfigureSpadeDuskLighting(Dictionary<string, Material> mats)
    {
        RenderSettings.skybox = mats["Skybox"];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.28f, 0.30f, 0.52f);
        RenderSettings.ambientEquatorColor = new Color(0.75f, 0.38f, 0.34f);
        RenderSettings.ambientGroundColor = new Color(0.11f, 0.12f, 0.22f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.42f, 0.27f, 0.36f);
        RenderSettings.fogDensity = 0.0115f;

        GameObject lightsRoot = GameObject.Find("Lights");
        Light dirLight = lightsRoot != null ? lightsRoot.GetComponentInChildren<Light>() : null;
        if (dirLight == null)
        {
            GameObject sunObj = new GameObject("SpadeDuskSun");
            dirLight = sunObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
        }

        // Low dramatic crimson-amber sunset catching every beveled castle brick edge
        dirLight.transform.rotation = Quaternion.Euler(22f, 32f, 0f);
        dirLight.color = new Color(1.0f, 0.70f, 0.46f);
        dirLight.intensity = 2.0f;
        dirLight.shadows = LightShadows.Soft;
        RenderSettings.sun = dirLight;

        Vector3 toSun = -dirLight.transform.forward;
        mats["Skybox"].SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));

        // Cool Spade frost-blue moonlight counter-fill (no shadows)
        GameObject oldFill = GameObject.Find("SpadeFrostFill");
        if (oldFill != null) Object.DestroyImmediate(oldFill);
        GameObject fillObj = new GameObject("SpadeFrostFill");
        if (lightsRoot != null) fillObj.transform.SetParent(lightsRoot.transform);
        Light fill = fillObj.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.transform.rotation = Quaternion.Euler(40f, 210f, 0f);
        fill.color = new Color(0.40f, 0.55f, 0.95f);
        fill.intensity = 0.65f;
        fill.shadows = LightShadows.None;
    }

    // -------------------------------------------------------------------------
    // PLAYABLE 2.5D CASTLE BRICK RAMPART LAYOUT (Z = 0, Ground Layer)
    // -------------------------------------------------------------------------
    private static void BuildPlayableRamparts(
        GameObject root,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int groundLayer)
    {
        // 1. Main Castle Brick Rampart Deck (X = -26 .. +26, top at Y = 0)
        CreateGroundBox(root, "MainRampart_Deck", new Vector3(0f, -1.0f, 0f), new Vector3(52f, 2.0f, 6.4f), mats["CastleBrick"], groundLayer);
        // Beveled front cornice molding running the entire rampart lip
        CreateVisualPrimitive(root, "Rampart_CorniceLip", PrimitiveType.Cube, new Vector3(0f, -0.18f, -3.25f), new Vector3(52.4f, 0.36f, 0.42f), Quaternion.identity, mats["DarkBrick"]);

        // Deep Gothic Arched Castle Viaduct Foundation below Y = -2 (grounded, dramatic bridge piers & pointed arches!)
        CreateVisualPrimitive(root, "Rampart_DeepBacking", PrimitiveType.Cube, new Vector3(0f, -6.5f, 1.4f), new Vector3(54f, 9.2f, 4.4f), Quaternion.identity, mats["DarkBrick"]);
        for (float x = -22f; x <= 22f; x += 6.2f)
        {
            // Heavy stone buttress piers
            CreateVisualPrimitive(root, $"ViaductPier_{x:F0}", PrimitiveType.Cube, new Vector3(x, -6.2f, -2.1f), new Vector3(1.75f, 8.8f, 2.5f), Quaternion.identity, mats["CastleBrick"]);
            CreateVisualPrimitive(root, $"ViaductPierCap_{x:F0}", PrimitiveType.Cube, new Vector3(x, -2.05f, -2.1f), new Vector3(2.15f, 0.45f, 2.85f), Quaternion.identity, mats["DarkBrick"]);
            // Pointed gothic bridge arch spanning between piers
            if (x < 20f)
            {
                CreateVisualMesh(root, $"ViaductArch_{x:F0}", meshes["GothicArch"], new Vector3(x + 3.1f, -4.6f, -2.1f), new Vector3(4.6f, 2.6f, 2.1f), Quaternion.identity, mats["DarkBrick"]);
            }
        }

        // Central Spade Heraldic Rune Medallion embedded in rampart floor at spawn
        CreateVisualPrimitive(root, "SpawnRune_OuterRing", PrimitiveType.Cylinder, new Vector3(0f, 0.015f, 0f), new Vector3(4.5f, 0.015f, 4.5f), Quaternion.identity, mats["CrimsonMagicHDR"]);
        CreateVisualPrimitive(root, "SpawnRune_InnerDisk", PrimitiveType.Cylinder, new Vector3(0f, 0.022f, 0f), new Vector3(4.0f, 0.016f, 4.0f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualPrimitive(root, "SpawnRune_SpadeDiamond", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Quaternion.Euler(0f, 45f, 0f), mats["CrimsonMagicHDR"]);

        // 2. LEFT WING: Gothic Pointed-Arch Slide Gatehouse (clearance Y = 1.35m for crouch-sliding!)
        CreateGroundBox(root, "SlideGatehouse_TopLintel", new Vector3(-12.5f, 1.98f, 0f), new Vector3(4.0f, 1.26f, 4.6f), mats["CastleBrick"], groundLayer);
        CreateVisualPrimitive(root, "SlideGatehouse_Cornice", PrimitiveType.Cube, new Vector3(-12.5f, 2.66f, 0f), new Vector3(4.5f, 0.22f, 5.0f), Quaternion.identity, mats["DarkBrick"]);
        // Wrought-iron portcullis spikes hanging slightly above clearance (at Y = 1.36, purely visual warning!)
        for (int s = -3; s <= 3; s++)
            CreateVisualMesh(root, $"PortcullisSpike_{s}", meshes["SpireRoof"], new Vector3(-12.5f + s * 0.48f, 1.40f, -2.2f), new Vector3(0.11f, 0.28f, 0.11f), Quaternion.Euler(180f, 0f, 0f), mats["WroughtIron"]);
        // Carved stone battlements on top of the gatehouse
        for (int b = -2; b <= 2; b++)
            CreateVisualPrimitive(root, $"Gatehouse_Merlon_{b}", PrimitiveType.Cube, new Vector3(-12.5f + b * 0.95f, 3.05f, 2.1f), new Vector3(0.55f, 0.65f, 0.55f), Quaternion.identity, mats["CastleBrick"]);
        // Gothic brick side support columns at Z = +-2.05 (leaving Z = 0 wide open to slide right through!)
        CreateVisualMesh(root, "Gatehouse_PillarBL", meshes["FlutedPillar"], new Vector3(-14.2f, 0f, 2.05f), new Vector3(0.9f, 0.92f, 0.9f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualMesh(root, "Gatehouse_PillarBR", meshes["FlutedPillar"], new Vector3(-10.8f, 0f, 2.05f), new Vector3(0.9f, 0.92f, 0.9f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualMesh(root, "Gatehouse_PillarFL", meshes["FlutedPillar"], new Vector3(-14.2f, 0f, -2.05f), new Vector3(0.82f, 0.92f, 0.82f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualMesh(root, "Gatehouse_PillarFR", meshes["FlutedPillar"], new Vector3(-10.8f, 0f, -2.05f), new Vector3(0.82f, 0.92f, 0.82f), Quaternion.identity, mats["DarkBrick"]);
        // Glowing crimson crest diamond on gatehouse front face
        CreateVisualPrimitive(root, "Gatehouse_Crest", PrimitiveType.Cube, new Vector3(-12.5f, 2.02f, -2.32f), new Vector3(0.55f, 0.55f, 0.08f), Quaternion.Euler(0f, 0f, 45f), mats["CrimsonMagicHDR"]);

        // 3. LEFT WING: Gothic Brick Cantilever / Rune Stone Platforms (Y = 2.5 -> 4.7)
        CreateGothicLedgePlatform(root, "GothicLedge_L1", new Vector3(-16.5f, 2.55f, 0f), new Vector3(3.8f, 0.65f, 3.8f), mats, groundLayer);
        CreateGothicLedgePlatform(root, "GothicLedge_L2", new Vector3(-21.8f, 4.70f, 0f), new Vector3(4.8f, 0.65f, 4.0f), mats, groundLayer);
        CreateGothicLedgePlatform(root, "GothicLedge_CenterHigh", new Vector3(-7.4f, 4.45f, 0f), new Vector3(4.4f, 0.65f, 3.8f), mats, groundLayer);

        // 4. RIGHT WING: Gothic Approach Ledge + Levitating Dark-Brick Wall-Jump Monolith + Keep Bastion!
        CreateGothicLedgePlatform(root, "GothicLedge_R1", new Vector3(9.4f, 2.25f, 0f), new Vector3(3.6f, 0.65f, 3.8f), mats, groundLayer);

        // Left wall of wall-jump shaft: Carved Gothic Brick Monolith (Y = 2.4..7.2) with crimson Spade rune core
        CreateGroundBox(root, "SpadeWallJump_Monolith", new Vector3(12.6f, 4.8f, 0f), new Vector3(1.5f, 4.8f, 4.4f), mats["CastleBrick"], groundLayer);
        CreateVisualPrimitive(root, "Monolith_Cap", PrimitiveType.Cube, new Vector3(12.6f, 7.32f, 0f), new Vector3(1.9f, 0.28f, 4.8f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualMesh(root, "Monolith_SpikeL", meshes["SpireRoof"], new Vector3(12.6f, 7.45f, -1.9f), new Vector3(0.28f, 1.1f, 0.28f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualMesh(root, "Monolith_SpikeR", meshes["SpireRoof"], new Vector3(12.6f, 7.45f, 1.9f), new Vector3(0.28f, 1.1f, 0.28f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualPrimitive(root, "Monolith_CrimsonRune", PrimitiveType.Cube, new Vector3(12.6f, 4.8f, -2.22f), new Vector3(0.26f, 3.2f, 0.08f), Quaternion.identity, mats["CrimsonMagicHDR"]);
        CreateVisualPrimitive(root, "Monolith_LevitateBase", PrimitiveType.Cube, new Vector3(12.6f, 2.34f, 0f), new Vector3(1.38f, 0.14f, 4.2f), Quaternion.identity, mats["CrimsonMagicHDR"]);

        // Right Massive Castle Keep Bastion (X = 18.2..25.6 -> 4.9m wall-jump chimney gap, balcony Y = 6.6)
        CreateGroundBox(root, "SpadeKeep_Bastion", new Vector3(21.9f, 3.3f, 0f), new Vector3(7.4f, 6.6f, 5.6f), mats["CastleBrick"], groundLayer);
        CreateVisualPrimitive(root, "SpadeKeep_Cornice", PrimitiveType.Cube, new Vector3(21.9f, 6.68f, 0f), new Vector3(8.0f, 0.32f, 6.0f), Quaternion.identity, mats["DarkBrick"]);
        // Tall gothic lancet window recessed on the Keep front brick wall
        CreateVisualPrimitive(root, "SpadeKeep_LancetFrame", PrimitiveType.Cube, new Vector3(21.9f, 3.4f, -2.82f), new Vector3(1.55f, 3.6f, 0.18f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualPrimitive(root, "SpadeKeep_LancetGlass", PrimitiveType.Cube, new Vector3(21.9f, 3.4f, -2.86f), new Vector3(1.15f, 3.1f, 0.12f), Quaternion.identity, mats["CrimsonMagicHDR"]);
        // Pointed gothic turret rising behind the Keep balcony (Z = +3.2)
        CreateVisualPrimitive(root, "SpadeKeep_BackTower", PrimitiveType.Cylinder, new Vector3(23.4f, 10.6f, 3.2f), new Vector3(3.6f, 4.2f, 3.6f), Quaternion.identity, mats["CastleBrick"]);
        CreateVisualMesh(root, "SpadeKeep_NeedleSpire", meshes["SpireRoof"], new Vector3(23.4f, 14.8f, 3.2f), new Vector3(2.45f, 7.6f, 2.45f), Quaternion.identity, mats["SpireSlate"]);
        CreateVisualPrimitive(root, "SpadeKeep_TurretWindow", PrimitiveType.Cube, new Vector3(23.4f, 11.2f, 1.42f), new Vector3(0.75f, 2.2f, 0.14f), Quaternion.identity, mats["BrazierGoldHDR"]);

        // 5. Left & Right Gothic Fortress Boundary Towers + Invisible Containment Colliders
        CreateInvisibleBoundary(root, "Boundary_LeftWall", new Vector3(-26.2f, 6.0f, 0f), new Vector3(1.5f, 18.0f, 6.0f), groundLayer);
        CreateInvisibleBoundary(root, "Boundary_RightWall", new Vector3(26.2f, 8.0f, 0f), new Vector3(1.5f, 22.0f, 6.0f), groundLayer);

        // Left Gothic Corner Watchtower (carved bricks + sharp needle spire + glowing slit window)
        CreateVisualPrimitive(root, "LeftCornerTower_Shaft", PrimitiveType.Cylinder, new Vector3(-27.2f, 5.2f, 0.6f), new Vector3(3.8f, 5.4f, 3.8f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualPrimitive(root, "LeftCornerTower_Ring", PrimitiveType.Cylinder, new Vector3(-27.2f, 10.4f, 0.6f), new Vector3(4.3f, 0.35f, 4.3f), Quaternion.identity, mats["CastleBrick"]);
        CreateVisualMesh(root, "LeftCornerTower_Spire", meshes["SpireRoof"], new Vector3(-27.2f, 10.75f, 0.6f), new Vector3(2.6f, 7.4f, 2.6f), Quaternion.identity, mats["SpireSlate"]);
        CreateVisualPrimitive(root, "LeftCornerTower_Window", PrimitiveType.Cube, new Vector3(-25.3f, 7.2f, 0.6f), new Vector3(0.18f, 2.1f, 0.7f), Quaternion.identity, mats["BrazierGoldHDR"]);

        // Right jagged frozen cliff crag framing the right edge (natural dark rock, no brick pattern)
        CreateVisualMesh(root, "RightEdge_Crag", meshes["JaggedMountain"], new Vector3(28.5f, 0f, 2.2f), new Vector3(5.2f, 13.5f, 4.5f), Quaternion.Euler(0f, 18f, 0f), mats["DistantMountain"]);
    }

    private static void CreateGothicLedgePlatform(
        GameObject parent,
        string name,
        Vector3 topCenter,
        Vector3 size,
        Dictionary<string, Material> mats,
        int groundLayer)
    {
        GameObject plat = new GameObject(name);
        plat.transform.SetParent(parent.transform);
        plat.transform.position = topCenter;

        CreateGroundBox(plat, "BrickSlab", new Vector3(topCenter.x, topCenter.y - size.y * 0.5f, topCenter.z), size, mats["CastleBrick"], groundLayer);
        // Stepped gothic corbel underside + glowing crimson/frost levitation trim
        CreateVisualPrimitive(plat, "CorbelLower", PrimitiveType.Cube, new Vector3(topCenter.x, topCenter.y - size.y - 0.16f, topCenter.z), new Vector3(size.x * 0.78f, 0.32f, size.z * 0.78f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualPrimitive(plat, "IronTrim", PrimitiveType.Cube, new Vector3(topCenter.x, topCenter.y - size.y * 0.5f, topCenter.z - size.z * 0.505f), new Vector3(size.x * 0.96f, 0.12f, 0.08f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualPrimitive(plat, "RuneUnderGlow", PrimitiveType.Cube, new Vector3(topCenter.x, topCenter.y - size.y - 0.34f, topCenter.z), new Vector3(size.x * 0.62f, 0.10f, size.z * 0.62f), Quaternion.identity, mats["FrostCrystalHDR"]);
    }

    // -------------------------------------------------------------------------
    // WATERTIGHT SLICEABLE GOTHIC PROPS (Z = 0, Sliceable Layer)
    // -------------------------------------------------------------------------
    private static void BuildSliceableGothicProps(
        GameObject root,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int sliceableLayer,
        Material capMat)
    {
        // Right of spawn: Carved Brick Fluted Pillar + Crimson Cursed Crystal + Iron-Banded Crates
        CreateSliceableProp(root, "Sliceable_GothicPillar_R", meshes["FlutedPillar"], new Vector3(4.9f, 0.02f, 0f), new Vector3(1.12f, 1.35f, 1.12f), Quaternion.identity, mats["BrickNoSnow"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_CrimsonCrystal_R", meshes["FrostCrystal"], new Vector3(7.2f, 0.02f, 0f), new Vector3(0.88f, 1.55f, 0.88f), Quaternion.Euler(0f, 18f, -10f), mats["CrimsonMagicHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_CastleCrate_A", meshes["IronCrate"], new Vector3(3.1f, 0.55f, 0f), Vector3.one * 1.05f, Quaternion.Euler(0f, 8f, 0f), mats["DarkWood"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_CastleCrate_B", meshes["IronCrate"], new Vector3(3.22f, 1.62f, 0f), Vector3.one * 0.92f, Quaternion.Euler(0f, -15f, 0f), mats["DarkWood"], sliceableLayer, capMat);

        // Left of spawn: Armored Training Post + Frost Crystal + Carved Stone Obelisk
        CreateSliceableProp(root, "Sliceable_TrainingPost_L", meshes["TrainingPost"], new Vector3(-4.6f, 0.02f, 0f), Vector3.one * 1.15f, Quaternion.Euler(0f, 14f, 0f), mats["DarkWood"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_FrostCrystal_L", meshes["FrostCrystal"], new Vector3(-6.8f, 0.02f, 0f), new Vector3(0.95f, 1.68f, 0.95f), Quaternion.Euler(0f, -20f, 8f), mats["FrostCrystalHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_GothicObelisk_L", meshes["GothicObelisk"], new Vector3(-9.1f, 0.02f, 0f), new Vector3(0.95f, 1.25f, 0.95f), Quaternion.identity, mats["BrickNoSnow"], sliceableLayer, capMat);

        // Left Frozen Crystal Shrine (beyond the gothic pointed-arch slide gatehouse!)
        CreateSliceableProp(root, "Sliceable_ShrineFrost_1", meshes["FrostCrystal"], new Vector3(-19.0f, 0.02f, 0f), new Vector3(0.92f, 1.85f, 0.92f), Quaternion.Euler(0f, 10f, 14f), mats["FrostCrystalHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_ShrineCrimson_2", meshes["FrostCrystal"], new Vector3(-20.6f, 0.02f, 0f), new Vector3(1.15f, 2.40f, 1.15f), Quaternion.Euler(0f, -15f, -4f), mats["CrimsonMagicHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_ShrineFrost_3", meshes["FrostCrystal"], new Vector3(-22.2f, 0.02f, 0f), new Vector3(0.85f, 1.60f, 0.85f), Quaternion.Euler(0f, 25f, -15f), mats["FrostCrystalHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_HighPost_L", meshes["TrainingPost"], new Vector3(-21.8f, 4.72f, 0f), Vector3.one * 1.1f, Quaternion.identity, mats["DarkWood"], sliceableLayer, capMat);

        // Center-high Gothic Ledge prize obelisk
        CreateSliceableProp(root, "Sliceable_MidObelisk", meshes["GothicObelisk"], new Vector3(-7.4f, 4.48f, 0f), new Vector3(0.85f, 1.25f, 0.85f), Quaternion.identity, mats["FrostCrystalHDR"], sliceableLayer, capMat);

        // Upper Spade Keep Balcony (Y = 6.6)
        CreateSliceableProp(root, "Sliceable_KeepPillar", meshes["FlutedPillar"], new Vector3(20.6f, 6.65f, 0f), new Vector3(1.08f, 1.38f, 1.08f), Quaternion.identity, mats["BrickNoSnow"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_KeepCrystal", meshes["FrostCrystal"], new Vector3(23.1f, 6.65f, 0f), new Vector3(1.05f, 1.95f, 1.05f), Quaternion.Euler(0f, 0f, -11f), mats["CrimsonMagicHDR"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_KeepCrate", meshes["IronCrate"], new Vector3(19.0f, 7.18f, 0f), Vector3.one * 0.95f, Quaternion.Euler(0f, 12f, 0f), mats["DarkWood"], sliceableLayer, capMat);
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

        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial = mat;

        MeshCollider mc = obj.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        mc.convex = true;

        Sliceable sl = obj.AddComponent<Sliceable>();
        sl.canBeSliced = true;
        sl.crossSectionMaterial = capMat;
    }

    // -------------------------------------------------------------------------
    // GOTHIC BATTLEMENTS, WROUGHT-IRON SPIKES, BANNERS & ROARING FIRE BRAZIERS
    // -------------------------------------------------------------------------
    private static void BuildGothicDecorAndBraziers(
        GameObject decorRoot,
        GameObject atmoRoot,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats)
    {
        // Gothic brick parapet battlements + wrought-iron spear fencing along Z = +3.2
        for (float x = -23f; x <= 17f; x += 3.8f)
        {
            if (Mathf.Abs(x) < 2.2f) continue; // Keep central cathedral vista open!
            // Brick parapet base + stepped merlon
            CreateVisualPrimitive(decorRoot, $"BattlementBase_{x:F0}", PrimitiveType.Cube, new Vector3(x, 0.55f, 3.25f), new Vector3(3.6f, 1.1f, 0.8f), Quaternion.identity, mats["CastleBrick"]);
            CreateVisualPrimitive(decorRoot, $"BattlementMerlon_{x:F0}", PrimitiveType.Cube, new Vector3(x - 1.1f, 1.38f, 3.25f), new Vector3(1.1f, 0.65f, 0.85f), Quaternion.identity, mats["DarkBrick"]);

            // Wrought-iron spiked fence bars between merlons
            for (int bar = 0; bar < 3; bar++)
            {
                float bx = x + 0.1f + bar * 0.52f;
                CreateVisualPrimitive(decorRoot, $"IronBar_{x:F0}_{bar}", PrimitiveType.Cylinder, new Vector3(bx, 1.55f, 3.25f), new Vector3(0.08f, 0.55f, 0.08f), Quaternion.identity, mats["WroughtIron"]);
                CreateVisualMesh(decorRoot, $"IronTip_{x:F0}_{bar}", meshes["SpireRoof"], new Vector3(bx, 2.08f, 3.25f), new Vector3(0.11f, 0.34f, 0.11f), Quaternion.identity, mats["WroughtIron"]);
            }
        }

        // Tall gothic pointed-arch stone colonnade silhouettes framing mid-ground (Z = +6.5)
        float[] archXs = { -17.5f, -8.5f, 8.5f };
        for (int i = 0; i < archXs.Length; i++)
        {
            float ax = archXs[i];
            CreateVisualMesh(decorRoot, $"BackArchPillarL_{i}", meshes["FlutedPillar"], new Vector3(ax - 2.2f, -0.1f, 6.2f), new Vector3(1.05f, 2.05f, 1.05f), Quaternion.identity, mats["DarkBrick"]);
            CreateVisualMesh(decorRoot, $"BackArchPillarR_{i}", meshes["FlutedPillar"], new Vector3(ax + 2.2f, -0.1f, 6.2f), new Vector3(1.05f, 2.05f, 1.05f), Quaternion.identity, mats["DarkBrick"]);
            CreateVisualMesh(decorRoot, $"BackPointedArch_{i}", meshes["GothicArch"], new Vector3(ax, 5.2f, 6.2f), new Vector3(4.6f, 2.6f, 1.3f), Quaternion.identity, mats["CastleBrick"]);
        }

        // Roaring Wrought-Iron Fire Braziers casting warm flickering light across the dark castle bricks!
        Vector3[] brazierPositions =
        {
            new Vector3(-16.0f, 0f, 2.65f),
            new Vector3(-9.6f, 0f, 2.65f),
            new Vector3(-2.65f, 0f, 2.65f),
            new Vector3(2.65f, 0f, 2.65f),
            new Vector3(10.8f, 0f, 2.65f),
            new Vector3(19.6f, 6.65f, 2.25f)
        };
        for (int i = 0; i < brazierPositions.Length; i++)
            CreateIronFireBrazier(decorRoot, atmoRoot, $"SpadeBrazier_{i}", brazierPositions[i], meshes, mats);

        // Tall Spade Kingdom Crimson & Silver Heraldic Banners
        CreateSpadeBanner(decorRoot, "SpadeBanner_Left", new Vector3(-3.9f, 0f, 3.6f), meshes, mats);
        CreateSpadeBanner(decorRoot, "SpadeBanner_Right", new Vector3(3.9f, 0f, 3.6f), meshes, mats);
        CreateSpadeBanner(decorRoot, "SpadeBanner_Keep", new Vector3(18.0f, 6.65f, 2.6f), meshes, mats);

        // Snow-dusted gnarled gothic dark pines tucked behind the rampart walls
        CreateGothicPine(decorRoot, "FrostPine_L1", new Vector3(-22.5f, -0.4f, 7.2f), 1.5f, meshes, mats);
        CreateGothicPine(decorRoot, "FrostPine_L2", new Vector3(-12.8f, -0.4f, 8.6f), 1.35f, meshes, mats);
        CreateGothicPine(decorRoot, "FrostPine_R1", new Vector3(13.8f, -0.4f, 8.2f), 1.55f, meshes, mats);
    }

    private static void CreateIronFireBrazier(
        GameObject decorRoot,
        GameObject atmoRoot,
        string name,
        Vector3 basePos,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats)
    {
        GameObject b = new GameObject(name);
        b.transform.SetParent(decorRoot.transform);
        b.transform.position = basePos;

        CreateVisualPrimitive(b, "StonePlinth", PrimitiveType.Cube, basePos + Vector3.up * 0.35f, new Vector3(0.85f, 0.7f, 0.85f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualPrimitive(b, "IronStem", PrimitiveType.Cylinder, basePos + Vector3.up * 1.15f, new Vector3(0.28f, 0.55f, 0.28f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualMesh(b, "IronBowl", meshes["BrazierBowl"], basePos + Vector3.up * 1.65f, new Vector3(0.68f, 0.58f, 0.68f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualMesh(b, "EmberBed", meshes["FrostCrystal"], basePos + Vector3.up * 1.85f, new Vector3(0.55f, 0.38f, 0.55f), Quaternion.identity, mats["BrazierGoldHDR"]);

        // Warm flickering URP Point Light under atmoRoot -> automatically gets flame particles & flicker from SpadeAtmosphere!
        GameObject lightObj = new GameObject($"{name}_Light");
        lightObj.transform.SetParent(atmoRoot.transform);
        lightObj.transform.position = basePos + new Vector3(0f, 2.45f, -0.65f);
        Light pt = lightObj.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.58f, 0.22f);
        pt.intensity = 8.5f;
        pt.range = 10.5f;
        pt.shadows = LightShadows.None;
    }

    private static void CreateSpadeBanner(GameObject parent, string name, Vector3 basePos, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject b = new GameObject(name);
        b.transform.SetParent(parent.transform);
        b.transform.position = basePos;

        CreateVisualPrimitive(b, "IronPole", PrimitiveType.Cylinder, basePos + Vector3.up * 2.5f, new Vector3(0.14f, 2.5f, 0.14f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualMesh(b, "PoleFinial", meshes["SpireRoof"], basePos + Vector3.up * 4.95f, new Vector3(0.22f, 0.65f, 0.22f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualPrimitive(b, "Crossbar", PrimitiveType.Cube, basePos + Vector3.up * 4.55f, new Vector3(1.25f, 0.12f, 0.14f), Quaternion.identity, mats["WroughtIron"]);
        CreateVisualPrimitive(b, "CrimsonCloth", PrimitiveType.Cube, basePos + new Vector3(0f, 3.15f, -0.06f), new Vector3(0.95f, 2.7f, 0.06f), Quaternion.identity, mats["BannerCrimson"]);
        // Stylized silver-white Spade / Diamond emblem on banner
        CreateVisualPrimitive(b, "SpadeEmblemTop", PrimitiveType.Cube, basePos + new Vector3(0f, 3.55f, -0.10f), new Vector3(0.36f, 0.36f, 0.05f), Quaternion.Euler(0f, 0f, 45f), mats["SilverTrim"]);
        CreateVisualPrimitive(b, "SpadeEmblemStem", PrimitiveType.Cube, basePos + new Vector3(0f, 3.18f, -0.10f), new Vector3(0.12f, 0.32f, 0.05f), Quaternion.identity, mats["SilverTrim"]);
    }

    private static void CreateGothicPine(GameObject parent, string name, Vector3 basePos, float scale, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject t = new GameObject(name);
        t.transform.SetParent(parent.transform);
        t.transform.position = basePos;

        CreateVisualPrimitive(t, "Trunk", PrimitiveType.Cylinder, basePos + Vector3.up * (1.2f * scale), new Vector3(0.38f * scale, 1.2f * scale, 0.38f * scale), Quaternion.identity, mats["DarkWood"]);
        CreateVisualMesh(t, "Crown", meshes["PineCrown"], basePos + Vector3.up * (1.8f * scale), new Vector3(0.88f, 1.25f, 0.88f) * scale, Quaternion.Euler(0f, basePos.x * 17f, 0f), mats["FrostPine"]);
    }

    // -------------------------------------------------------------------------
    // SPADE KINGDOM DARK GOTHIC CITADEL & FROZEN PEAKS BACKDROP (Z = +16 .. +55)
    // -------------------------------------------------------------------------
    private static void BuildSpadeCitadelBackdrop(GameObject root, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        // Jagged snow-dusted frozen mountain range framing the valley
        CreateVisualMesh(root, "Peak_FarLeft", meshes["JaggedMountain"], new Vector3(-36f, -6f, 44f), new Vector3(22f, 29f, 16f), Quaternion.Euler(0f, 15f, 0f), mats["DistantMountain"]);
        CreateVisualMesh(root, "Peak_MidLeft", meshes["JaggedMountain"], new Vector3(-18f, -6f, 38f), new Vector3(16f, 22f, 14f), Quaternion.Euler(0f, -22f, 0f), mats["DistantMountain"]);
        CreateVisualMesh(root, "Peak_MidRight", meshes["JaggedMountain"], new Vector3(20f, -6f, 40f), new Vector3(18f, 24f, 14f), Quaternion.Euler(0f, 30f, 0f), mats["DistantMountain"]);
        CreateVisualMesh(root, "Peak_FarRight", meshes["JaggedMountain"], new Vector3(38f, -6f, 48f), new Vector3(24f, 32f, 16f), Quaternion.Euler(0f, -12f, 0f), mats["DistantMountain"]);

        // Massive Gothic Arched Bridge Viaduct spanning the chasm in mid-distance (Z = +20)
        for (int i = -3; i <= 3; i++)
        {
            float bx = i * 5.8f;
            CreateVisualPrimitive(root, $"DistViaductPier_{i}", PrimitiveType.Cube, new Vector3(bx, -2.5f, 20.5f), new Vector3(1.5f, 10.0f, 1.8f), Quaternion.identity, mats["DarkBrick"]);
            if (i < 3)
                CreateVisualMesh(root, $"DistViaductArch_{i}", meshes["GothicArch"], new Vector3(bx + 2.9f, 0.8f, 20.5f), new Vector3(4.5f, 3.0f, 1.7f), Quaternion.identity, mats["DarkBrick"]);
        }
        CreateVisualPrimitive(root, "DistViaductRoad", PrimitiveType.Cube, new Vector3(0f, 2.75f, 20.5f), new Vector3(40f, 0.9f, 2.1f), Quaternion.identity, mats["CastleBrick"]);

        // ICONIC SPADE KINGDOM DARK GOTHIC CITADEL (centered in the dusk vista, Z = +33!)
        GameObject citadel = CreateChild(root, "SpadeKingdom_RoyalCitadel");
        Vector3 cPos = new Vector3(0f, -1.0f, 33f);

        // Massive rocky cliff fortress pedestal
        CreateVisualMesh(citadel, "CitadelCrag", meshes["JaggedMountain"], cPos + new Vector3(0f, -5.5f, 1f), new Vector3(17f, 12.5f, 12f), Quaternion.identity, mats["DarkBrick"]);
        CreateVisualPrimitive(citadel, "CitadelCurtainWall", PrimitiveType.Cube, cPos + new Vector3(0f, 4.0f, 0f), new Vector3(16.5f, 6.2f, 5.5f), Quaternion.identity, mats["CastleBrick"]);

        // Towering central needle-spired Gothic Cathedral Keep
        CreateGothicNeedleTower(citadel, "GrandSpadeKeep", cPos + new Vector3(0f, 4.2f, 0.5f), 2.8f, 13.5f, 11.5f, meshes, mats["CastleBrick"], mats["SpireSlate"], mats["CrimsonMagicHDR"]);
        // Twin dramatic flanking needle spires
        CreateGothicNeedleTower(citadel, "Spire_WestInner", cPos + new Vector3(-5.8f, 3.2f, 0.2f), 1.85f, 10.2f, 8.8f, meshes, mats["DarkBrick"], mats["SpireSlate"], mats["BrazierGoldHDR"]);
        CreateGothicNeedleTower(citadel, "Spire_EastInner", cPos + new Vector3(5.8f, 3.2f, 0.2f), 1.85f, 10.6f, 9.2f, meshes, mats["DarkBrick"], mats["SpireSlate"], mats["BrazierGoldHDR"]);
        // Outer slim gothic watch-spires
        CreateGothicNeedleTower(citadel, "Spire_WestOuter", cPos + new Vector3(-10.2f, 1.5f, 2.0f), 1.35f, 8.5f, 7.2f, meshes, mats["DarkBrick"], mats["SpireSlate"], mats["CrimsonMagicHDR"]);
        CreateGothicNeedleTower(citadel, "Spire_EastOuter", cPos + new Vector3(10.5f, 1.8f, 2.2f), 1.45f, 9.0f, 7.6f, meshes, mats["DarkBrick"], mats["SpireSlate"], mats["CrimsonMagicHDR"]);

        // Giant glowing gothic rose/diamond stained glass emblem on the central fortress facade!
        CreateVisualPrimitive(citadel, "CitadelRoseFrame", PrimitiveType.Cube, cPos + new Vector3(0f, 11.2f, -2.5f), new Vector3(2.4f, 2.4f, 0.4f), Quaternion.Euler(0f, 0f, 45f), mats["WroughtIron"]);
        CreateVisualPrimitive(citadel, "CitadelRoseGlass", PrimitiveType.Cube, cPos + new Vector3(0f, 11.2f, -2.65f), new Vector3(1.85f, 1.85f, 0.2f), Quaternion.Euler(0f, 0f, 45f), mats["CrimsonMagicHDR"]);
    }

    private static void CreateGothicNeedleTower(
        GameObject parent,
        string name,
        Vector3 basePos,
        float radius,
        float height,
        float spireHeight,
        Dictionary<string, Mesh> meshes,
        Material brickMat,
        Material roofMat,
        Material windowMat)
    {
        GameObject t = new GameObject(name);
        t.transform.SetParent(parent.transform);
        t.transform.position = basePos;

        CreateVisualPrimitive(t, "BrickShaft", PrimitiveType.Cylinder, basePos + Vector3.up * (height * 0.5f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), Quaternion.identity, brickMat);
        // Overhanging gothic crown collar ring
        CreateVisualPrimitive(t, "CrownCollar", PrimitiveType.Cylinder, basePos + Vector3.up * (height - 0.35f), new Vector3(radius * 2.3f, 0.45f, radius * 2.3f), Quaternion.identity, brickMat);
        // Razor-sharp gothic needle spire roof
        CreateVisualMesh(t, "NeedleSpire", meshes["SpireRoof"], basePos + Vector3.up * height, new Vector3(radius * 1.45f, spireHeight, radius * 1.45f), Quaternion.identity, roofMat);
        // Tall slim glowing gothic lancet windows
        CreateVisualPrimitive(t, "LancetTop", PrimitiveType.Cube, basePos + new Vector3(0f, height * 0.74f, -radius * 0.96f), new Vector3(radius * 0.32f, radius * 1.15f, 0.22f), Quaternion.identity, windowMat);
        CreateVisualPrimitive(t, "LancetMid", PrimitiveType.Cube, basePos + new Vector3(0f, height * 0.38f, -radius * 0.96f), new Vector3(radius * 0.28f, radius * 0.95f, 0.22f), Quaternion.identity, windowMat);
    }

    private static void BuildDuskLightShafts(GameObject root, Dictionary<string, Material> mats)
    {
        float[] xs = { -10.5f, -1.0f, 9.0f };
        for (int i = 0; i < xs.Length; i++)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
            beam.name = $"SpadeDuskBeam_{i}";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform);
            beam.transform.position = new Vector3(xs[i], 7.0f, 5.2f + i * 1.4f);
            beam.transform.rotation = Quaternion.Euler(0f, 0f, -26f);
            beam.transform.localScale = new Vector3(3.8f, 19f, 1f);
            MeshRenderer mr = beam.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mats["Sunbeam"];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    // -------------------------------------------------------------------------
    // HELPERS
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

    private static void CreateInvisibleBoundary(GameObject parent, string name, Vector3 pos, Vector3 size, int layer)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent.transform);
        obj.transform.position = pos;
        obj.layer = layer;
        obj.AddComponent<BoxCollider>().size = size;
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
    // SPADE KINGDOM MATERIALS
    // -------------------------------------------------------------------------
    private static Dictionary<string, Material> GenerateAllSpadeMaterials()
    {
        var dict = new Dictionary<string, Material>();

        Shader brick = Shader.Find("MagicGame/GothicCastleBrick");
        Shader toon = Shader.Find("MagicGame/StylizedLowPolyToon");
        Shader sky = Shader.Find("MagicGame/GoldenHourMagicSkybox");
        Shader beam = Shader.Find("MagicGame/CozySunbeam");

        // Dramatic Spade Kingdom Crimson-Amber Sunset into Frozen Midnight-Indigo Sky
        dict["Skybox"] = SaveMat("Mat_SpadeDuskSkybox", sky, m =>
        {
            m.SetColor("_ZenithColor", new Color(0.06f, 0.08f, 0.22f));
            m.SetColor("_MidSkyColor", new Color(0.36f, 0.18f, 0.38f));
            m.SetColor("_HorizonColor", new Color(0.95f, 0.44f, 0.28f));
            m.SetColor("_GroundColor", new Color(0.11f, 0.11f, 0.22f));
            m.SetColor("_SunColor", new Color(3.6f, 1.7f, 0.85f));
            m.SetColor("_CloudLitColor", new Color(1.0f, 0.65f, 0.45f));
            m.SetColor("_CloudShadowColor", new Color(0.24f, 0.15f, 0.34f));
            m.SetFloat("_SunSize", 0.075f);
            m.SetFloat("_CloudCoverage", 0.54f);
            m.SetFloat("_StarIntensity", 1.15f);
        });

        dict["Sunbeam"] = SaveMat("Mat_SpadeDuskBeam", beam, m =>
        {
            m.SetColor("_BeamColor", new Color(1.3f, 0.65f, 0.38f, 0.09f));
            m.SetFloat("_ShimmerSpeed", 0.45f);
        });

        // Procedural Triplanar Castle Brick Materials!
        dict["CastleBrick"] = SaveMat("Mat_SpadeCastleBrick", brick, m =>
        {
            m.SetColor("_BrickColorA", new Color(0.34f, 0.37f, 0.49f));
            m.SetColor("_BrickColorB", new Color(0.23f, 0.25f, 0.35f));
            m.SetColor("_MortarColor", new Color(0.08f, 0.09f, 0.14f));
            m.SetColor("_ShadowColor", new Color(0.16f, 0.18f, 0.34f));
            m.SetColor("_HighlightColor", new Color(1.0f, 0.84f, 0.70f));
            m.SetColor("_RimColor", new Color(1.25f, 0.65f, 0.38f));
            m.SetFloat("_RimStrength", 0.48f);
            m.SetVector("_BrickScale", new Vector4(0.92f, 1.85f, 0f, 0f));
            m.SetFloat("_MortarWidth", 0.058f);
            m.SetFloat("_BevelStrength", 0.95f);
            m.SetFloat("_SnowAmount", 0.30f);
            m.SetColor("_SnowColor", new Color(0.84f, 0.90f, 0.98f));
        });

        dict["DarkBrick"] = SaveMat("Mat_SpadeDarkBrick", brick, m =>
        {
            m.SetColor("_BrickColorA", new Color(0.22f, 0.24f, 0.34f));
            m.SetColor("_BrickColorB", new Color(0.15f, 0.16f, 0.24f));
            m.SetColor("_MortarColor", new Color(0.05f, 0.06f, 0.10f));
            m.SetColor("_ShadowColor", new Color(0.12f, 0.14f, 0.28f));
            m.SetColor("_HighlightColor", new Color(0.95f, 0.80f, 0.68f));
            m.SetColor("_RimColor", new Color(1.0f, 0.58f, 0.38f));
            m.SetFloat("_RimStrength", 0.38f);
            m.SetVector("_BrickScale", new Vector4(0.85f, 1.7f, 0f, 0f));
            m.SetFloat("_MortarWidth", 0.062f);
            m.SetFloat("_BevelStrength", 1.0f);
            m.SetFloat("_SnowAmount", 0.32f);
            m.SetColor("_SnowColor", new Color(0.80f, 0.86f, 0.96f));
        });

        dict["BrickNoSnow"] = SaveMat("Mat_SpadePillarBrick", brick, m =>
        {
            m.SetColor("_BrickColorA", new Color(0.38f, 0.40f, 0.52f));
            m.SetColor("_BrickColorB", new Color(0.26f, 0.28f, 0.38f));
            m.SetColor("_MortarColor", new Color(0.09f, 0.09f, 0.15f));
            m.SetColor("_ShadowColor", new Color(0.16f, 0.18f, 0.34f));
            m.SetColor("_HighlightColor", new Color(1.0f, 0.86f, 0.72f));
            m.SetColor("_RimColor", new Color(1.3f, 0.7f, 0.4f));
            m.SetFloat("_RimStrength", 0.52f);
            m.SetVector("_BrickScale", new Vector4(1.35f, 2.35f, 0f, 0f));
            m.SetFloat("_MortarWidth", 0.055f);
            m.SetFloat("_BevelStrength", 0.9f);
            m.SetFloat("_SnowAmount", 0.05f);
        });

        // Stylized Toon Accent & HDR Magic Materials
        dict["WroughtIron"] = SaveToonMat("Mat_WroughtIron", toon, new Color(0.13f, 0.14f, 0.20f), new Color(0.06f, 0.07f, 0.13f), 0.75f, Color.black);
        dict["SpireSlate"] = SaveToonMat("Mat_SpadeSpireSlate", toon, new Color(0.15f, 0.19f, 0.34f), new Color(0.08f, 0.10f, 0.24f), 0.62f, Color.black);
        dict["DarkWood"] = SaveToonMat("Mat_SpadeDarkWood", toon, new Color(0.36f, 0.22f, 0.17f), new Color(0.16f, 0.10f, 0.18f), 0.35f, Color.black);
        dict["BannerCrimson"] = SaveToonMat("Mat_SpadeBannerCrimson", toon, new Color(0.58f, 0.11f, 0.20f), new Color(0.24f, 0.06f, 0.18f), 0.45f, Color.black);
        dict["SilverTrim"] = SaveToonMat("Mat_SpadeSilverTrim", toon, new Color(0.84f, 0.88f, 0.95f), new Color(0.45f, 0.50f, 0.68f), 0.8f, new Color(0.4f, 0.45f, 0.6f));
        dict["FrostPine"] = SaveToonMat("Mat_SpadeFrostPine", toon, new Color(0.18f, 0.32f, 0.36f), new Color(0.10f, 0.16f, 0.28f), 0.45f, Color.black);
        dict["DistantMountain"] = SaveToonMat("Mat_SpadeFrozenPeaks", toon, new Color(0.30f, 0.28f, 0.44f), new Color(0.15f, 0.15f, 0.30f), 0.35f, Color.black);

        dict["FrostCrystalHDR"] = SaveToonMat("Mat_SpadeFrostCrystalHDR", toon, new Color(0.28f, 0.82f, 1.0f), new Color(0.10f, 0.35f, 0.65f), 0.9f, new Color(0.32f, 1.95f, 3.35f));
        dict["CrimsonMagicHDR"] = SaveToonMat("Mat_SpadeCrimsonMagicHDR", toon, new Color(0.95f, 0.18f, 0.38f), new Color(0.38f, 0.06f, 0.22f), 0.9f, new Color(3.4f, 0.32f, 0.82f));
        dict["BrazierGoldHDR"] = SaveToonMat("Mat_SpadeBrazierGoldHDR", toon, new Color(1.0f, 0.72f, 0.22f), new Color(0.7f, 0.3f, 0.08f), 0.6f, new Color(4.2f, 1.85f, 0.32f));

        return dict;
    }

    private static Material SaveToonMat(string fileName, Shader shader, Color baseCol, Color shadowCol, float rimStrength, Color hdrEmission)
    {
        return SaveMat(fileName, shader, m =>
        {
            m.SetColor("_BaseColor", baseCol);
            m.SetColor("_ShadowColor", shadowCol);
            m.SetColor("_HighlightColor", new Color(1.0f, 0.86f, 0.72f));
            m.SetColor("_RimColor", new Color(1.25f, 0.65f, 0.42f));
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
    // PROCEDURAL GOTHIC LOW-POLY MESHES (Watertight & Outward-Wound!)
    // -------------------------------------------------------------------------
    private static Dictionary<string, Mesh> GenerateAllGothicMeshes()
    {
        var dict = new Dictionary<string, Mesh>();
        dict["GothicArch"] = SaveMesh("Spade_GothicPointedArch", CreateGothicPointedArchMesh());
        dict["FlutedPillar"] = SaveMesh("Spade_FlutedGothicPillar", CreateFlutedPillarMesh());
        dict["GothicObelisk"] = SaveMesh("Spade_GothicObelisk", CreateGothicObeliskMesh());
        dict["FrostCrystal"] = SaveMesh("Spade_FrostCrystal", CreateFrostCrystalMesh());
        dict["IronCrate"] = SaveMesh("Spade_IronCrate", CreateChamferedCrateMesh());
        dict["TrainingPost"] = SaveMesh("Spade_TrainingPost", CreateTrainingPostMesh());
        dict["BrazierBowl"] = SaveMesh("Spade_IronBrazierBowl", CreateBrazierBowlMesh());
        dict["SpireRoof"] = SaveMesh("Spade_GothicSpireRoof", CreateConeMesh(6, 1.0f, 1.0f));
        dict["JaggedMountain"] = SaveMesh("Spade_JaggedMountain", CreateJaggedPeakMesh());
        dict["PineCrown"] = SaveMesh("Spade_GothicPineCrown", CreatePineCrownMesh());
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

    // Extruded 3D Gothic Pointed Lancet Arch block (outer rect [-0.5..0.5, 0..1], peaked ogive cutout underneath!)
    private static Mesh CreateGothicPointedArchMesh()
    {
        // Build arch as 10 radial segments around a pointed gothic inner curve from left (-0.5,0) -> peak (0,0.72) -> right (+0.5,0)
        int segs = 10;
        Vector2[] innerPts = new Vector2[segs + 1];
        Vector2[] outerPts = new Vector2[segs + 1];

        for (int i = 0; i <= segs; i++)
        {
            float t = (float)i / segs; // 0 = left, 0.5 = apex, 1 = right
            float x = Mathf.Lerp(-0.5f, 0.5f, t);
            float distFromCenter = Mathf.Abs(t - 0.5f) * 2f; // 0 at apex, 1 at sides
            // Gothic pointed arch curve (steeper cusp at apex than a semicircle!)
            float innerY = 0.72f * (1f - Mathf.Pow(distFromCenter, 1.55f));
            innerPts[i] = new Vector2(x, innerY);
            outerPts[i] = new Vector2(x, 1.0f);
        }

        var rawVerts = new List<Vector3>();
        var rawTris = new List<int>();
        float zF = -0.5f, zB = 0.5f;

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = rawVerts.Count;
            rawVerts.Add(a); rawVerts.Add(b); rawVerts.Add(c); rawVerts.Add(d);
            rawTris.Add(idx); rawTris.Add(idx + 1); rawTris.Add(idx + 2);
            rawTris.Add(idx); rawTris.Add(idx + 2); rawTris.Add(idx + 3);
        }

        for (int i = 0; i < segs; i++)
        {
            Vector3 i0F = new Vector3(innerPts[i].x, innerPts[i].y, zF);
            Vector3 i1F = new Vector3(innerPts[i + 1].x, innerPts[i + 1].y, zF);
            Vector3 o0F = new Vector3(outerPts[i].x, outerPts[i].y, zF);
            Vector3 o1F = new Vector3(outerPts[i + 1].x, outerPts[i + 1].y, zF);

            Vector3 i0B = new Vector3(innerPts[i].x, innerPts[i].y, zB);
            Vector3 i1B = new Vector3(innerPts[i + 1].x, innerPts[i + 1].y, zB);
            Vector3 o0B = new Vector3(outerPts[i].x, outerPts[i].y, zB);
            Vector3 o1B = new Vector3(outerPts[i + 1].x, outerPts[i + 1].y, zB);

            // Front face (-Z)
            AddQuad(i0F, o0F, o1F, i1F);
            // Back face (+Z)
            AddQuad(i1B, o1B, o0B, i0B);
            // Top edge (+Y)
            AddQuad(o0F, o0B, o1B, o1F);
            // Underside pointed arch soffit
            AddQuad(i0B, i0F, i1F, i1B);
        }

        // Left & right end caps
        AddQuad(new Vector3(-0.5f, 0f, zB), new Vector3(-0.5f, 1f, zB), new Vector3(-0.5f, 1f, zF), new Vector3(-0.5f, 0f, zF));
        AddQuad(new Vector3(0.5f, 0f, zF), new Vector3(0.5f, 1f, zF), new Vector3(0.5f, 1f, zB), new Vector3(0.5f, 0f, zB));

        return BuildFlatShadedMesh(rawVerts, rawTris);
    }

    private static Mesh CreateFlutedPillarMesh()
    {
        float[] heights = { 0f, 0.30f, 0.48f, 0.65f, 2.35f, 2.52f, 2.75f, 3.0f };
        float[] radii = { 0.74f, 0.74f, 0.56f, 0.44f, 0.42f, 0.56f, 0.72f, 0.72f };
        return CreateLatheMesh(8, heights, radii, true, true);
    }

    private static Mesh CreateGothicObeliskMesh()
    {
        float[] heights = { 0f, 0.35f, 0.5f, 2.4f, 3.05f };
        float[] radii = { 0.68f, 0.68f, 0.52f, 0.30f, 0.001f };
        return CreateLatheMesh(4, heights, radii, true, false, Mathf.PI * 0.25f);
    }

    private static Mesh CreateFrostCrystalMesh()
    {
        float[] heights = { 0f, 0.25f, 1.85f, 2.65f };
        float[] radii = { 0.40f, 0.55f, 0.40f, 0.001f };
        return CreateLatheMesh(6, heights, radii, true, false);
    }

    private static Mesh CreateChamferedCrateMesh()
    {
        float[] heights = { -0.5f, -0.42f, 0.42f, 0.5f };
        float[] radii = { 0.58f, 0.68f, 0.68f, 0.58f };
        return CreateLatheMesh(4, heights, radii, true, true, Mathf.PI * 0.25f);
    }

    private static Mesh CreateTrainingPostMesh()
    {
        float[] heights = { 0f, 0.25f, 0.38f, 1.15f, 1.28f, 1.72f, 1.85f, 2.22f, 2.38f };
        float[] radii = { 0.48f, 0.48f, 0.22f, 0.24f, 0.56f, 0.58f, 0.24f, 0.34f, 0.20f };
        return CreateLatheMesh(6, heights, radii, true, true);
    }

    private static Mesh CreateBrazierBowlMesh()
    {
        float[] heights = { 0f, 0.22f, 0.75f, 0.92f };
        float[] radii = { 0.35f, 0.55f, 1.0f, 0.88f };
        return CreateLatheMesh(8, heights, radii, true, true);
    }

    private static Mesh CreateConeMesh(int sides, float radius, float height)
    {
        float[] heights = { 0f, height };
        float[] radii = { radius, 0.001f };
        return CreateLatheMesh(sides, heights, radii, true, false);
    }

    private static Mesh CreateJaggedPeakMesh()
    {
        float[] heights = { 0f, 0.38f, 0.74f, 1.0f };
        float[] radii = { 1.0f, 0.62f, 0.26f, 0.001f };
        return CreateLatheMesh(6, heights, radii, true, false, 0.2f);
    }

    private static Mesh CreatePineCrownMesh()
    {
        float[] heights = { 0f, 1.65f, 1.2f, 2.9f, 2.45f, 4.45f };
        float[] radii = { 1.4f, 0.32f, 1.1f, 0.26f, 0.8f, 0.001f };
        return CreateLatheMesh(7, heights, radii, true, false);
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
                int a0 = rowA + s, a1 = rowA + next, b0 = rowB + s, b1 = rowB + next;
                rawTris.Add(a0); rawTris.Add(b0); rawTris.Add(a1);
                rawTris.Add(a1); rawTris.Add(b0); rawTris.Add(b1);
            }
        }

        if (capBottom)
        {
            int c = rawVerts.Count;
            rawVerts.Add(new Vector3(0f, heights[0], 0f));
            for (int s = 0; s < sides; s++)
            {
                rawTris.Add(c); rawTris.Add(s); rawTris.Add((s + 1) % sides);
            }
        }

        if (capTop)
        {
            int topRow = (ringCount - 1) * sides;
            int c = rawVerts.Count;
            rawVerts.Add(new Vector3(0f, heights[ringCount - 1], 0f));
            for (int s = 0; s < sides; s++)
            {
                rawTris.Add(c); rawTris.Add(topRow + (s + 1) % sides); rawTris.Add(topRow + s);
            }
        }

        return BuildFlatShadedMesh(rawVerts, rawTris);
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

            float shade = 0.94f + 0.12f * Mathf.Abs(Mathf.Sin(v0.x * 11.3f + v1.y * 6.7f + v2.z * 5.3f));
            Color c = new Color(shade, shade, shade, 1f);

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
            AssetDatabase.CreateFolder("Assets/_Environment", "SpadeMeshes");
        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/_Environment", "SpadeMaterials");
    }
}
#endif
