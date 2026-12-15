#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class SmallMagicMeadowBuilder
{
    private const string MeshDir = "Assets/_Environment/MeadowMeshes";
    private const string MatDir = "Assets/_Environment/MeadowMaterials";
    private const string SourceScenePath = "Assets/Scenes/Main.unity";
    private const string TargetScenePath = "Assets/Scenes/SmallMagicMeadow.unity";

    [MenuItem("Magic Game/Build Small Magic Sunny Meadow Scene")]
    public static void BuildMeadowScene()
    {
        EnsureFolders();

        var meshes = GenerateAllMeadowMeshes();
        var mats = GenerateAllMeadowMaterials();

        // Clone Main.unity -> SmallMagicMeadow.unity so Player, Camera, Volume, Input stay wired identically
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

        ConfigureSunnyDaylight(mats);

        GameObject envRoot = new GameObject("SmallMagicMeadow_Env");
        GameObject gameplayRoot = CreateChild(envRoot, "01_Playable_Meadow_And_Platforms");
        GameObject churchRoot = CreateChild(envRoot, "02_Elden_Church_Ruins");
        GameObject sliceablesRoot = CreateChild(envRoot, "03_Sliceable_Limestone_And_Props");
        GameObject grassRoot = CreateChild(envRoot, "04_Slender_Reactive_Grass_And_Flowers");
        GameObject villageRoot = CreateChild(envRoot, "05_Tudor_Village_Windmill_And_Trees");
        GameObject hillsRoot = CreateChild(envRoot, "06_Rolling_Hills_And_Stream");
        GameObject atmoRoot = CreateChild(envRoot, "07_Meadow_Atmosphere");
        var atmo = atmoRoot.AddComponent<MeadowAtmosphere>();

        BuildPlayableMeadowAndWestRuins(gameplayRoot, meshes, mats, groundLayer);
        BuildEldenChurchRuins(churchRoot, atmoRoot, meshes, mats, groundLayer);
        BuildSliceableMeadowProps(sliceablesRoot, meshes, mats, sliceableLayer, capMat);
        BuildSwayingGrassAndFlowers(grassRoot, meshes, mats);
        Transform rotor = BuildVillageAndTrees(villageRoot, meshes, mats);
        atmo.windmillRotor = rotor;
        BuildRollingHillsAndStream(hillsRoot, meshes, mats);

        GameObject player = GameObject.Find("Player");
        if (player != null)
            player.transform.position = new Vector3(0f, 0.05f, 0f);

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.transform.position = new Vector3(0f, 3.0f, -15.0f);
            mainCam.clearFlags = CameraClearFlags.Skybox;
            var sc = mainCam.GetComponent<SmoothCamera25D>();
            if (sc != null)
                sc.baseOffset = new Vector3(0f, 2.4f, -15.0f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, TargetScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[SmallMagicMeadowBuilder] Built expanded 100m Small Magic Meadow + Elden Church Ruins at {TargetScenePath}");
    }

    // -------------------------------------------------------------------------
    // BRIGHT AIRY GHIBLI / SMALL MAGIC DAYLIGHT LIGHTING
    // -------------------------------------------------------------------------
    private static void ConfigureSunnyDaylight(Dictionary<string, Material> mats)
    {
        RenderSettings.skybox = mats["Skybox"];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 0.98f);
        RenderSettings.ambientEquatorColor = new Color(0.84f, 0.90f, 0.86f);
        RenderSettings.ambientGroundColor = new Color(0.30f, 0.46f, 0.26f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.75f, 0.85f, 0.95f);
        RenderSettings.fogDensity = 0.0072f;

        GameObject lightsRoot = GameObject.Find("Lights");
        Light dirLight = lightsRoot != null ? lightsRoot.GetComponentInChildren<Light>() : null;
        if (dirLight == null)
        {
            GameObject sunObj = new GameObject("SunnyDaylightSun");
            dirLight = sunObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
        }

        dirLight.transform.rotation = Quaternion.Euler(46f, 36f, 0f);
        dirLight.color = new Color(1.0f, 0.96f, 0.86f);
        dirLight.intensity = 2.05f;
        dirLight.shadows = LightShadows.Soft;
        RenderSettings.sun = dirLight;

        Vector3 toSun = -dirLight.transform.forward;
        mats["Skybox"].SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));

        GameObject oldFill = GameObject.Find("MeadowSkyFill");
        if (oldFill != null) Object.DestroyImmediate(oldFill);
        GameObject fillObj = new GameObject("MeadowSkyFill");
        if (lightsRoot != null) fillObj.transform.SetParent(lightsRoot.transform);
        Light fill = fillObj.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.transform.rotation = Quaternion.Euler(35f, 215f, 0f);
        fill.color = new Color(0.68f, 0.82f, 1.0f);
        fill.intensity = 0.55f;
        fill.shadows = LightShadows.None;
    }

    // -------------------------------------------------------------------------
    // EXPANDED 100m MEADOW FLOOR, WINDING DIRT ROAD & WEST VILLAGE PLATFORMS
    // -------------------------------------------------------------------------
    private static void BuildPlayableMeadowAndWestRuins(
        GameObject root,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int groundLayer)
    {
        // Vast seamless green meadow plane (X = -56 .. +58, Z = -20 .. +36) — zero cliff cut-off anywhere!
        CreateGroundBox(root, "Meadow_PlayableFloor", new Vector3(2f, -1.0f, 8.0f), new Vector3(124f, 2.0f, 60.0f), mats["MeadowSoilGrass"], groundLayer);

        // Winding ochre dirt road stretching from the West Village through Spawn all the way to the Ruined Church!
        CreateVisualPrimitive(root, "DirtPath_West", PrimitiveType.Cube, new Vector3(-24f, 0.01f, 0.1f), new Vector3(44f, 0.03f, 2.2f), Quaternion.identity, mats["DirtPath"]);
        CreateVisualPrimitive(root, "DirtPath_Center", PrimitiveType.Cube, new Vector3(6f, 0.01f, 0f), new Vector3(24f, 0.03f, 2.3f), Quaternion.identity, mats["DirtPath"]);
        CreateVisualPrimitive(root, "DirtPath_HillTrail1", PrimitiveType.Cube, new Vector3(-6.5f, 0.015f, 6.0f), new Vector3(2.4f, 0.03f, 11f), Quaternion.Euler(0f, 22f, 0f), mats["DirtPath"]);
        CreateVisualPrimitive(root, "DirtPath_HillTrail2", PrimitiveType.Cube, new Vector3(-3.5f, 0.25f, 15.5f), new Vector3(2.0f, 0.05f, 12f), Quaternion.Euler(-3f, 10f, 0f), mats["DirtPath"]);

        // WEST VILLAGE PARKOUR RUINS (X = -44 .. -28, cleanly west of the Tudor cottage vista!)
        CreateGroundBox(root, "WestRuin_ArchTop", new Vector3(-30.5f, 2.02f, 0f), new Vector3(4.0f, 1.34f, 4.2f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "WestRuin_ArchCap", PrimitiveType.Cube, new Vector3(-30.5f, 2.74f, 0f), new Vector3(4.5f, 0.22f, 4.6f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualPrimitive(root, "WestRuin_ArchPillarBL", PrimitiveType.Cube, new Vector3(-32.2f, 1.0f, 1.85f), new Vector3(0.9f, 2.0f, 0.9f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualPrimitive(root, "WestRuin_ArchPillarBR", PrimitiveType.Cube, new Vector3(-28.8f, 1.0f, 1.85f), new Vector3(0.9f, 2.0f, 0.9f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualPrimitive(root, "WestRuin_ArchPillarFL", PrimitiveType.Cube, new Vector3(-32.2f, 1.0f, -1.85f), new Vector3(0.85f, 2.0f, 0.85f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualPrimitive(root, "WestRuin_ArchPillarFR", PrimitiveType.Cube, new Vector3(-28.8f, 1.0f, -1.85f), new Vector3(0.85f, 2.0f, 0.85f), Quaternion.identity, mats["LimestoneBrick"]);

        CreateGroundBox(root, "WestRuin_Ledge1", new Vector3(-36.8f, 2.35f, 0f), new Vector3(4.2f, 0.65f, 3.6f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "WestRuin_Ledge1Sup", PrimitiveType.Cube, new Vector3(-36.8f, 1.1f, 1.6f), new Vector3(1.2f, 2.2f, 1.1f), Quaternion.identity, mats["LimestoneBrick"]);

        CreateGroundBox(root, "WestRuin_TowerDeck", new Vector3(-43.2f, 4.45f, 0f), new Vector3(5.6f, 0.75f, 4.2f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "WestRuin_TowerBase", PrimitiveType.Cube, new Vector3(-43.2f, 2.05f, 1.9f), new Vector3(5.2f, 4.1f, 1.2f), Quaternion.identity, mats["LimestoneBrick"]);

        // Clean Invisible Arena Boundaries (X = -48 and X = +52 -> full 100m wide playground!)
        CreateInvisibleBoundary(root, "Boundary_West", new Vector3(-48.5f, 8f, 0f), new Vector3(1.5f, 24f, 8f), groundLayer);
        CreateInvisibleBoundary(root, "Boundary_East", new Vector3(52.5f, 10f, 0f), new Vector3(1.5f, 28f, 8f), groundLayer);
    }

    // -------------------------------------------------------------------------
    // ELDEN RING CHURCH OF ELLEH-INSPIRED RUINED CATHEDRAL (X = +15 .. +50)
    // -------------------------------------------------------------------------
    private static void BuildEldenChurchRuins(
        GameObject root,
        GameObject atmoRoot,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int groundLayer)
    {
        // 1. Weathered Raised Limestone Nave Floor (X = +15 .. +38, slight 0.14m step up!)
        CreateGroundBox(root, "Church_NaveFloor", new Vector3(26.5f, -0.43f, 0.8f), new Vector3(23.0f, 1.14f, 8.6f), mats["LimestoneBrick"], groundLayer);
        // Broken entrance stone threshold steps on west side
        CreateVisualPrimitive(root, "Church_EntryStep", PrimitiveType.Cube, new Vector3(14.5f, 0.04f, 0f), new Vector3(1.6f, 0.16f, 4.8f), Quaternion.identity, mats["LimestoneBrick"]);

        // 2. WEST PORTAL: Ruined Pointed Gothic Entry Arch (X = +15.8, slide-under clearance Y = 1.48m OR jump over!)
        CreateGroundBox(root, "ChurchPortal_TopLintel", new Vector3(15.8f, 2.25f, 0f), new Vector3(2.4f, 1.28f, 4.6f), mats["LimestoneBrick"], groundLayer);
        CreateVisualMesh(root, "ChurchPortal_PointedCrown", meshes["GothicArch"], new Vector3(15.8f, 3.85f, 2.0f), new Vector3(4.2f, 2.6f, 1.1f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(root, "ChurchPortal_PillarBL", meshes["FlutedChurchPillar"], new Vector3(15.8f, 0.14f, 2.05f), new Vector3(0.95f, 1.75f, 0.95f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(root, "ChurchPortal_PillarFL", meshes["FlutedChurchPillar"], new Vector3(15.8f, 0.14f, -2.05f), new Vector3(0.88f, 1.25f, 0.88f), Quaternion.identity, mats["LimestoneBrick"]);

        // 3. GRAND OPEN-SKY GOTHIC NAVE COLONNADE (Z = +4.4, spanning X = +16.5 .. +36.5!)
        // 4 majestic tall pointed limestone arches with broken jagged clerestory wall above, open to the blue sky!
        float[] archCenters = { 19.0f, 24.0f, 29.0f, 34.0f };
        for (int i = 0; i <= archCenters.Length; i++)
        {
            float px = 16.5f + i * 5.0f;
            float pillarH = (i == 1 || i == 2) ? 2.65f : 2.35f; // Taller toward the ruined sanctuary center!
            CreateVisualMesh(root, $"ChurchNave_Pier_{i}", meshes["FlutedChurchPillar"], new Vector3(px, 0.12f, 4.4f), new Vector3(1.15f, pillarH, 1.15f), Quaternion.identity, mats["LimestoneBrick"]);
            // Exterior flying-buttress stone spurs behind piers
            CreateVisualPrimitive(root, $"ChurchNave_Buttress_{i}", PrimitiveType.Cube, new Vector3(px, 2.4f, 5.45f), new Vector3(0.95f, 4.6f, 1.4f), Quaternion.identity, mats["LimestoneWeathered"]);
        }

        for (int i = 0; i < archCenters.Length; i++)
        {
            float ax = archCenters[i];
            // Tall pointed gothic arch spanning between piers (bottom at Y=4.8, top at Y=8.0)
            CreateVisualMesh(root, $"ChurchNave_PointedArch_{i}", meshes["GothicArch"], new Vector3(ax, 6.2f, 4.4f), new Vector3(4.8f, 3.2f, 1.15f), Quaternion.identity, mats["LimestoneBrick"]);

            // Low weathered parapet stone wall along the bottom of the nave windows (broken gaps for light!)
            float wallH = (i == 1 || i == 2) ? 2.2f : 1.55f;
            CreateVisualPrimitive(root, $"ChurchNave_LowerWall_{i}", PrimitiveType.Cube, new Vector3(ax, 0.14f + wallH * 0.5f, 4.6f), new Vector3(4.6f, wallH, 0.75f), Quaternion.identity, mats["LimestoneWeathered"]);

            // Broken irregular upper ruin stonework above the arches (iconic Elden Ring silhouette!)
            if (i == 0 || i == 1 || i == 3)
            {
                float rubbleH = i == 1 ? 2.2f : 1.35f;
                CreateVisualPrimitive(root, $"ChurchNave_BrokenClerestory_{i}", PrimitiveType.Cube, new Vector3(ax - 0.5f, 7.8f + rubbleH * 0.5f, 4.4f), new Vector3(3.2f, rubbleH, 0.95f), Quaternion.identity, mats["LimestoneBrick"]);
            }
        }

        // Tall Broken Sanctuary Apse Gable & Rose Window Silhouette framing the center of the church (X = +26.5, Z = +5.2)
        CreateVisualPrimitive(root, "ChurchApse_LeftWall", PrimitiveType.Cube, new Vector3(23.5f, 5.2f, 5.2f), new Vector3(2.2f, 10.2f, 1.2f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualPrimitive(root, "ChurchApse_RightWall", PrimitiveType.Cube, new Vector3(29.5f, 4.6f, 5.2f), new Vector3(2.2f, 9.0f, 1.2f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(root, "ChurchApse_HighArch", meshes["GothicArch"], new Vector3(26.5f, 8.8f, 5.2f), new Vector3(5.6f, 3.6f, 1.25f), Quaternion.identity, mats["LimestoneBrick"]);

        // 4. ICONIC GOLDEN SITE-OF-GRACE STYLE ALTAR SHRINE (X = +26.5, Z = +2.4)
        CreateVisualPrimitive(root, "ChurchAltar_Step", PrimitiveType.Cube, new Vector3(26.5f, 0.30f, 2.4f), new Vector3(4.2f, 0.34f, 2.2f), Quaternion.identity, mats["LimestoneWeathered"]);
        CreateVisualPrimitive(root, "ChurchAltar_Table", PrimitiveType.Cube, new Vector3(26.5f, 0.92f, 2.4f), new Vector3(2.6f, 0.95f, 1.3f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(root, "ChurchAltar_GraceCrystal", meshes["GraceFlame"], new Vector3(26.5f, 1.55f, 2.4f), new Vector3(0.45f, 0.95f, 0.45f), Quaternion.identity, mats["GoldenGraceHDR"]);

        // Warm golden Grace Point Light + slanted daylight sunbeams pouring through the broken cathedral roof!
        GameObject graceLightObj = new GameObject("ChurchGrace_PointLight");
        graceLightObj.transform.SetParent(atmoRoot.transform);
        graceLightObj.transform.position = new Vector3(26.5f, 2.4f, 1.6f);
        Light gl = graceLightObj.AddComponent<Light>();
        gl.type = LightType.Point;
        gl.color = new Color(1.0f, 0.85f, 0.42f);
        gl.intensity = 7.5f;
        gl.range = 11f;
        gl.shadows = LightShadows.None;

        float[] beamXs = { 20.5f, 26.5f, 32.5f };
        for (int b = 0; b < beamXs.Length; b++)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
            beam.name = $"ChurchRoof_Sunbeam_{b}";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(atmoRoot.transform);
            beam.transform.position = new Vector3(beamXs[b], 5.8f, 2.6f);
            beam.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
            beam.transform.localScale = new Vector3(2.8f, 15f, 1f);
            MeshRenderer mr = beam.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mats["ChurchSunbeam"];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // 5. PLAYABLE BROKEN CHOIR LOFT & VAULTED BALCONIES INSIDE THE CHURCH (Z = 0)
        CreateGroundBox(root, "ChurchChoir_Ledge1", new Vector3(21.8f, 2.45f, 0f), new Vector3(4.2f, 0.62f, 3.6f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "ChurchChoir_Ledge1Bracket", PrimitiveType.Cube, new Vector3(21.8f, 1.98f, 1.2f), new Vector3(3.2f, 0.45f, 1.2f), Quaternion.identity, mats["LimestoneWeathered"]);

        CreateGroundBox(root, "ChurchChoir_Ledge2", new Vector3(30.6f, 4.65f, 0f), new Vector3(4.8f, 0.65f, 3.8f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "ChurchChoir_Ledge2Bracket", PrimitiveType.Cube, new Vector3(30.6f, 4.15f, 1.3f), new Vector3(3.6f, 0.5f, 1.3f), Quaternion.identity, mats["LimestoneWeathered"]);

        // 6. FAR EAST: RUINED CHURCH BELLTOWER WALL-JUMP CHIMNEY & HIGH OVERLOOK (X = +39 .. +51)
        CreateGroundBox(root, "Belltower_WallLeft", new Vector3(39.0f, 4.8f, 0f), new Vector3(1.5f, 4.8f, 4.2f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "Belltower_WallLeftCap", PrimitiveType.Cube, new Vector3(39.0f, 7.3f, 0f), new Vector3(1.9f, 0.28f, 4.6f), Quaternion.identity, mats["LimestoneWeathered"]);

        // Massive East Belltower Keep (left wall at X = +44.0 -> clean 4.9m wall-jump chimney!, top balcony Y = 6.8)
        CreateGroundBox(root, "Belltower_MainKeep", new Vector3(47.4f, 3.4f, 0f), new Vector3(6.8f, 6.8f, 5.4f), mats["LimestoneBrick"], groundLayer);
        CreateVisualPrimitive(root, "Belltower_BalconyCornice", PrimitiveType.Cube, new Vector3(47.4f, 6.9f, 0f), new Vector3(7.4f, 0.30f, 5.8f), Quaternion.identity, mats["LimestoneWeathered"]);

        // Ruined Belfry Arched Crown rising behind the East Belltower Balcony (Z = +2.8)
        CreateVisualMesh(root, "Belfry_PillarL", meshes["FlutedChurchPillar"], new Vector3(45.2f, 6.9f, 2.6f), new Vector3(0.95f, 1.65f, 0.95f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(root, "Belfry_PillarR", meshes["FlutedChurchPillar"], new Vector3(49.6f, 6.9f, 2.6f), new Vector3(0.95f, 1.65f, 0.95f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(root, "Belfry_Arch", meshes["GothicArch"], new Vector3(47.4f, 11.4f, 2.6f), new Vector3(4.6f, 2.8f, 1.15f), Quaternion.identity, mats["LimestoneBrick"]);
    }

    // -------------------------------------------------------------------------
    // SLICEABLE LIMESTONE CHURCH COLUMNS, RUIN WALLS & WOODEN PROPS (Z = 0)
    // -------------------------------------------------------------------------
    private static void BuildSliceableMeadowProps(
        GameObject root,
        Dictionary<string, Mesh> meshes,
        Dictionary<string, Material> mats,
        int sliceableLayer,
        Material capMat)
    {
        // Central Meadow Glade (Spawn area)
        CreateSliceableProp(root, "Sliceable_MeadowPillar_R", meshes["FlutedChurchPillar"], new Vector3(5.4f, 0.02f, 0f), new Vector3(1.08f, 1.32f, 1.08f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_MeadowCrate_1", meshes["WoodenCrate"], new Vector3(3.2f, 0.55f, 0f), Vector3.one * 1.05f, Quaternion.Euler(0f, 10f, 0f), mats["WarmTimber"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_MeadowCrate_2", meshes["WoodenCrate"], new Vector3(3.35f, 1.62f, 0f), Vector3.one * 0.90f, Quaternion.Euler(0f, -14f, 0f), mats["WarmTimber"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_TrainingPost_L", meshes["TrainingPost"], new Vector3(-4.8f, 0.02f, 0f), Vector3.one * 1.12f, Quaternion.Euler(0f, 14f, 0f), mats["WarmTimber"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_MeadowPillar_L", meshes["FlutedChurchPillar"], new Vector3(-8.5f, 0.02f, 0f), new Vector3(1.0f, 1.25f, 1.0f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);

        // West Village & Cottage Yard
        CreateSliceableProp(root, "Sliceable_VillageCrate_1", meshes["WoodenCrate"], new Vector3(-16.5f, 0.55f, 0f), Vector3.one * 1.05f, Quaternion.Euler(0f, -8f, 0f), mats["WarmTimber"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_VillagePost_2", meshes["TrainingPost"], new Vector3(-24.2f, 0.02f, 0f), Vector3.one * 1.12f, Quaternion.identity, mats["WarmTimber"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_WestRuinBlock", meshes["RuinBlock"], new Vector3(-34.2f, 1.25f, 0f), new Vector3(1.55f, 2.5f, 1.35f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_WestTowerPillar", meshes["FlutedChurchPillar"], new Vector3(-43.2f, 4.85f, 0f), new Vector3(1.0f, 1.25f, 1.0f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);

        // Inside the Elden Ring-Inspired Ruined Church!
        CreateSliceableProp(root, "Sliceable_ChurchPillar_1", meshes["FlutedChurchPillar"], new Vector3(19.2f, 0.16f, 0f), new Vector3(1.12f, 1.55f, 1.12f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_ChurchRuinWall_2", meshes["RuinBlock"], new Vector3(23.8f, 1.35f, 0f), new Vector3(1.65f, 2.4f, 1.35f), Quaternion.identity, mats["LimestoneWeathered"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_ChurchPillar_3", meshes["FlutedChurchPillar"], new Vector3(29.0f, 0.16f, 0f), new Vector3(1.15f, 1.72f, 1.15f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_ChurchCrate_4", meshes["WoodenCrate"], new Vector3(33.2f, 0.68f, 0f), Vector3.one * 1.05f, Quaternion.Euler(0f, 16f, 0f), mats["WarmTimber"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_ChurchChoirPillar", meshes["FlutedChurchPillar"], new Vector3(30.6f, 5.0f, 0f), new Vector3(0.95f, 1.2f, 0.95f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);

        // Atop East Belltower Overlook (Y = 6.8)
        CreateSliceableProp(root, "Sliceable_BelltowerPillar", meshes["FlutedChurchPillar"], new Vector3(46.2f, 6.85f, 0f), new Vector3(1.1f, 1.5f, 1.1f), Quaternion.identity, mats["LimestoneBrick"], sliceableLayer, capMat);
        CreateSliceableProp(root, "Sliceable_BelltowerCrate", meshes["WoodenCrate"], new Vector3(48.8f, 7.38f, 0f), Vector3.one * 1.0f, Quaternion.Euler(0f, -12f, 0f), mats["WarmTimber"], sliceableLayer, capMat);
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
    // SLENDER, REACTIVE WIND-SWAYING MEADOW GRASS & DELICATE WILDFLOWERS
    // -------------------------------------------------------------------------
    private static void BuildSwayingGrassAndFlowers(GameObject root, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject grassObj = new GameObject("Meadow_SlenderReactiveGrass");
        grassObj.transform.SetParent(root.transform);
        grassObj.transform.position = Vector3.zero;
        grassObj.AddComponent<MeshFilter>().sharedMesh = meshes["MeadowGrassField"];
        MeshRenderer mr = grassObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mats["WindGrass"];
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    // -------------------------------------------------------------------------
    // TUDOR VILLAGE, SPINNING HILLSIDE WINDMILL & SUNLIT GHIBLI TREES
    // -------------------------------------------------------------------------
    private static Transform BuildVillageAndTrees(GameObject root, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        // Primary Tudor Half-Timbered Cottage on Left (X = -19.5) + Pale Watchtower behind it
        CreateTudorCottage(root, "TudorCottage_Main", new Vector3(-19.5f, 0f, 6.6f), 1.0f, mats);
        CreateVisualPrimitive(root, "WestVillage_CastleTower", PrimitiveType.Cylinder, new Vector3(-23.2f, 5.4f, 12.8f), new Vector3(5.4f, 5.8f, 5.4f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualPrimitive(root, "WestVillage_TowerRim", PrimitiveType.Cylinder, new Vector3(-23.2f, 11.0f, 12.8f), new Vector3(6.0f, 0.55f, 6.0f), Quaternion.identity, mats["LimestoneBrick"]);

        // Second cozy small cottage further west (X = -38.5, Z = +9.2)
        CreateTudorCottage(root, "TudorCottage_WestSmall", new Vector3(-38.5f, 0f, 9.2f), 0.78f, mats);

        // Spinning Wooden Windmill overlooking the central wildflower glade (X = +6.5, Z = +11.4)
        Transform rotor = CreateWoodenWindmill(root, "HillsideWindmill", new Vector3(6.5f, 0.2f, 11.4f), meshes, mats);

        // Lush Sunlit Ghibli Leafy Trees across the whole 100m vista!
        CreateSunlitLeafyTree(root, "SunlitTree_W1", new Vector3(-44.5f, 0f, 8.8f), 1.55f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_W2", new Vector3(-31.5f, 0f, 9.2f), 1.45f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_W3", new Vector3(-11.8f, 0f, 8.4f), 1.38f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_C1", new Vector3(-1.2f, 0.1f, 12.2f), 1.60f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_E1", new Vector3(12.2f, 0.1f, 10.6f), 1.38f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_ChurchL", new Vector3(17.5f, 0f, 12.8f), 1.55f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_ChurchR", new Vector3(36.2f, 0f, 11.4f), 1.50f, meshes, mats);
        CreateSunlitLeafyTree(root, "SunlitTree_FarEast", new Vector3(48.5f, 0f, 10.2f), 1.65f, meshes, mats);

        // Natural meadow boulders
        CreateVisualMesh(root, "MeadowRock_1", meshes["MeadowBoulder"], new Vector3(-5.8f, 0.15f, 8.4f), new Vector3(1.1f, 0.65f, 0.9f), Quaternion.Euler(0f, 25f, 0f), mats["MeadowRock"]);
        CreateVisualMesh(root, "MeadowRock_2", meshes["MeadowBoulder"], new Vector3(3.4f, 0.12f, 6.2f), new Vector3(0.85f, 0.5f, 0.75f), Quaternion.Euler(0f, -40f, 0f), mats["MeadowRock"]);
        CreateVisualMesh(root, "MeadowRock_3", meshes["MeadowBoulder"], new Vector3(41.5f, 0.2f, 6.8f), new Vector3(1.5f, 0.85f, 1.2f), Quaternion.Euler(0f, 62f, 0f), mats["MeadowRock"]);

        return rotor;
    }

    private static void CreateTudorCottage(GameObject parent, string name, Vector3 basePos, float scale, Dictionary<string, Material> mats)
    {
        GameObject c = new GameObject(name);
        c.transform.SetParent(parent.transform);
        c.transform.position = basePos;

        CreateVisualPrimitive(c, "PlasterWalls", PrimitiveType.Cube, basePos + Vector3.up * (1.9f * scale), new Vector3(6.8f, 3.8f, 5.2f) * scale, Quaternion.identity, mats["CottagePlaster"]);
        CreateVisualPrimitive(c, "StoneBase", PrimitiveType.Cube, basePos + Vector3.up * (0.25f * scale), new Vector3(7.05f, 0.5f, 5.45f) * scale, Quaternion.identity, mats["LimestoneBrick"]);

        float frontZ = basePos.z - 2.63f * scale;
        CreateVisualPrimitive(c, "Beam_Top", PrimitiveType.Cube, new Vector3(basePos.x, basePos.y + 3.65f * scale, frontZ), new Vector3(6.95f, 0.24f, 0.14f) * scale, Quaternion.identity, mats["DarkTimber"]);
        CreateVisualPrimitive(c, "Beam_Mid", PrimitiveType.Cube, new Vector3(basePos.x, basePos.y + 1.95f * scale, frontZ), new Vector3(6.95f, 0.22f, 0.14f) * scale, Quaternion.identity, mats["DarkTimber"]);
        for (int i = -2; i <= 2; i++)
            CreateVisualPrimitive(c, $"Beam_Vert_{i}", PrimitiveType.Cube, new Vector3(basePos.x + i * 1.65f * scale, basePos.y + 1.9f * scale, frontZ), new Vector3(0.22f, 3.7f, 0.14f) * scale, Quaternion.identity, mats["DarkTimber"]);

        // Clean pitched Tudor gable roof
        CreateVisualPrimitive(c, "RoofFrontSlope", PrimitiveType.Cube, basePos + new Vector3(0f, 4.92f, -1.48f) * scale, new Vector3(7.6f, 0.35f, 3.95f) * scale, Quaternion.Euler(-36f, 0f, 0f), mats["CottageRoof"]);
        CreateVisualPrimitive(c, "RoofBackSlope", PrimitiveType.Cube, basePos + new Vector3(0f, 4.92f, 1.48f) * scale, new Vector3(7.6f, 0.35f, 3.95f) * scale, Quaternion.Euler(36f, 0f, 0f), mats["CottageRoof"]);
        CreateVisualPrimitive(c, "RoofRidge", PrimitiveType.Cube, basePos + new Vector3(0f, 6.08f, 0f) * scale, new Vector3(7.7f, 0.28f, 0.34f) * scale, Quaternion.identity, mats["DarkTimber"]);

        // Tall red-brick chimney
        CreateVisualPrimitive(c, "BrickChimney", PrimitiveType.Cube, basePos + new Vector3(2.9f, 3.7f, -0.4f) * scale, new Vector3(1.15f, 7.4f, 1.15f) * scale, Quaternion.identity, mats["ChimneyBrick"]);
        CreateVisualPrimitive(c, "ChimneyCap", PrimitiveType.Cube, basePos + new Vector3(2.9f, 7.45f, -0.4f) * scale, new Vector3(1.38f, 0.25f, 1.38f) * scale, Quaternion.identity, mats["LimestoneBrick"]);

        // Glowing windows
        CreateVisualPrimitive(c, "WindowL", PrimitiveType.Cube, new Vector3(basePos.x - 1.65f * scale, basePos.y + 2.75f * scale, frontZ - 0.04f), new Vector3(0.95f, 0.85f, 0.08f) * scale, Quaternion.identity, mats["CozyWindowGlow"]);
        CreateVisualPrimitive(c, "WindowR", PrimitiveType.Cube, new Vector3(basePos.x + 0.82f * scale, basePos.y + 2.75f * scale, frontZ - 0.04f), new Vector3(0.95f, 0.85f, 0.08f) * scale, Quaternion.identity, mats["CozyWindowGlow"]);

        // Wooden garden fence
        for (int p = -2; p <= 2; p++)
            CreateVisualPrimitive(c, $"FencePost_{p}", PrimitiveType.Cube, basePos + new Vector3(p * 1.4f, 0.45f, -3.7f) * scale, new Vector3(0.16f, 0.9f, 0.16f) * scale, Quaternion.identity, mats["DarkTimber"]);
        CreateVisualPrimitive(c, "FenceRailTop", PrimitiveType.Cube, basePos + new Vector3(0f, 0.72f, -3.7f) * scale, new Vector3(6.0f, 0.11f, 0.10f) * scale, Quaternion.identity, mats["DarkTimber"]);
        CreateVisualPrimitive(c, "FenceRailBot", PrimitiveType.Cube, basePos + new Vector3(0f, 0.36f, -3.7f) * scale, new Vector3(6.0f, 0.11f, 0.10f) * scale, Quaternion.identity, mats["DarkTimber"]);
    }

    private static Transform CreateWoodenWindmill(GameObject parent, string name, Vector3 basePos, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject wm = new GameObject(name);
        wm.transform.SetParent(parent.transform);
        wm.transform.position = basePos;

        CreateVisualPrimitive(wm, "StoneBase", PrimitiveType.Cube, basePos + Vector3.up * 1.15f, new Vector3(3.4f, 2.3f, 3.4f), Quaternion.identity, mats["LimestoneBrick"]);
        CreateVisualMesh(wm, "TimberTower", meshes["WindmillTower"], basePos + Vector3.up * 2.2f, new Vector3(1.55f, 5.4f, 1.55f), Quaternion.identity, mats["WarmTimber"]);
        CreateVisualMesh(wm, "RedCapRoof", meshes["RoofCone"], basePos + Vector3.up * 7.5f, new Vector3(1.45f, 2.2f, 1.45f), Quaternion.identity, mats["WindmillRoofRed"]);

        GameObject rotor = new GameObject("Windmill_SailRotor");
        rotor.transform.SetParent(wm.transform);
        rotor.transform.position = basePos + new Vector3(0f, 7.1f, -1.55f);
        rotor.transform.localRotation = Quaternion.Euler(0f, 0f, 22f);

        CreateVisualPrimitive(rotor, "Hub", PrimitiveType.Cylinder, rotor.transform.position, new Vector3(0.55f, 0.35f, 0.55f), Quaternion.Euler(90f, 0f, 0f), mats["DarkTimber"]);

        for (int b = 0; b < 4; b++)
        {
            GameObject bladePivot = new GameObject($"Blade_{b}");
            bladePivot.transform.SetParent(rotor.transform, false);
            bladePivot.transform.localRotation = Quaternion.Euler(0f, 0f, b * 90f);

            GameObject spar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(spar.GetComponent<Collider>());
            spar.transform.SetParent(bladePivot.transform, false);
            spar.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            spar.transform.localScale = new Vector3(0.18f, 4.4f, 0.14f);
            spar.GetComponent<MeshRenderer>().sharedMaterial = mats["DarkTimber"];

            GameObject sail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(sail.GetComponent<Collider>());
            sail.transform.SetParent(bladePivot.transform, false);
            sail.transform.localPosition = new Vector3(0.45f, 2.55f, 0.04f);
            sail.transform.localScale = new Vector3(0.82f, 3.2f, 0.06f);
            sail.GetComponent<MeshRenderer>().sharedMaterial = mats["WindmillSail"];
        }

        return rotor.transform;
    }

    private static void CreateSunlitLeafyTree(GameObject parent, string name, Vector3 basePos, float scale, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        GameObject t = new GameObject(name);
        t.transform.SetParent(parent.transform);
        t.transform.position = basePos;

        CreateVisualPrimitive(t, "Trunk", PrimitiveType.Cylinder, basePos + Vector3.up * (1.6f * scale), new Vector3(0.55f * scale, 1.6f * scale, 0.55f * scale), Quaternion.identity, mats["DarkTimber"]);
        CreateVisualMesh(t, "LeafMain", meshes["LeafBlob"], basePos + Vector3.up * (3.9f * scale), Vector3.one * (1.85f * scale), Quaternion.Euler(0f, 15f, 0f), mats["SunlitFoliage"]);
        CreateVisualMesh(t, "LeafLeft", meshes["LeafBlob"], basePos + new Vector3(-1.15f * scale, 3.35f * scale, -0.25f), Vector3.one * (1.35f * scale), Quaternion.Euler(10f, 80f, 0f), mats["SunlitFoliage"]);
        CreateVisualMesh(t, "LeafRight", meshes["LeafBlob"], basePos + new Vector3(1.15f * scale, 3.25f * scale, 0.2f), Vector3.one * (1.42f * scale), Quaternion.Euler(-12f, 155f, 0f), mats["SunlitFoliage"]);
        CreateVisualMesh(t, "LeafTop", meshes["LeafBlob"], basePos + new Vector3(0.15f * scale, 4.95f * scale, 0.1f), Vector3.one * (1.22f * scale), Quaternion.Euler(5f, 220f, 0f), mats["SunlitFoliage"]);
    }

    // -------------------------------------------------------------------------
    // EXPANSIVE ROLLING HILLS, DISTANT PINES & SPARKLING STREAM
    // -------------------------------------------------------------------------
    private static void BuildRollingHillsAndStream(GameObject root, Dictionary<string, Mesh> meshes, Dictionary<string, Material> mats)
    {
        CreateVisualPrimitive(root, "MeadowStream", PrimitiveType.Cube, new Vector3(2.0f, -0.02f, 17.5f), new Vector3(105f, 0.06f, 2.6f), Quaternion.Euler(0f, -3f, 0f), mats["MeadowStream"]);

        // Wide rolling sunlit green hills across the entire 100m horizon
        CreateVisualMesh(root, "Hill_FarWest", meshes["RollingHill"], new Vector3(-48f, -2.5f, 28f), new Vector3(26f, 9.5f, 16f), Quaternion.identity, mats["MeadowHillMid"]);
        CreateVisualMesh(root, "Hill_MidWest", meshes["RollingHill"], new Vector3(-22f, -2.5f, 29f), new Vector3(26f, 8.8f, 16f), Quaternion.identity, mats["MeadowHillMid"]);
        CreateVisualMesh(root, "Hill_Center", meshes["RollingHill"], new Vector3(2f, -3.0f, 33f), new Vector3(30f, 9.5f, 18f), Quaternion.identity, mats["MeadowHillMid"]);
        CreateVisualMesh(root, "Hill_MidEast", meshes["RollingHill"], new Vector3(28f, -2.8f, 31f), new Vector3(28f, 9.2f, 17f), Quaternion.identity, mats["MeadowHillMid"]);
        CreateVisualMesh(root, "Hill_FarEast", meshes["RollingHill"], new Vector3(54f, -2.5f, 29f), new Vector3(28f, 10.5f, 16f), Quaternion.identity, mats["MeadowHillMid"]);

        CreateVisualMesh(root, "Hill_Distant1", meshes["RollingHill"], new Vector3(-42f, -3.5f, 56f), new Vector3(42f, 15.5f, 22f), Quaternion.identity, mats["MeadowHillFar"]);
        CreateVisualMesh(root, "Hill_Distant2", meshes["RollingHill"], new Vector3(4f, -3.5f, 60f), new Vector3(48f, 16.5f, 24f), Quaternion.identity, mats["MeadowHillFar"]);
        CreateVisualMesh(root, "Hill_Distant3", meshes["RollingHill"], new Vector3(48f, -3.5f, 56f), new Vector3(44f, 16.0f, 22f), Quaternion.identity, mats["MeadowHillFar"]);

        for (int i = -6; i <= 7; i++)
        {
            float px = i * 8.2f;
            float pz = 33f + (Mathf.Abs(i) % 3) * 5.2f;
            float py = 1.6f + (Mathf.Abs(i) % 2) * 1.4f;
            CreateVisualMesh(root, $"HorizonPine_{i + 6}", meshes["DistantPine"], new Vector3(px, py, pz), Vector3.one * (1.25f + (Mathf.Abs(i) % 3) * 0.35f), Quaternion.identity, mats["MeadowHillFar"]);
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
    // MATERIALS
    // -------------------------------------------------------------------------
    private static Dictionary<string, Material> GenerateAllMeadowMaterials()
    {
        var dict = new Dictionary<string, Material>();

        Shader sky = Shader.Find("MagicGame/SunnyMeadowSkybox");
        Shader grass = Shader.Find("MagicGame/WindSwayMeadowGrass");
        Shader foliage = Shader.Find("MagicGame/SunlitFoliageToon");
        Shader brick = Shader.Find("MagicGame/GothicCastleBrick");
        Shader toon = Shader.Find("MagicGame/StylizedLowPolyToon");
        Shader beam = Shader.Find("MagicGame/CozySunbeam");

        dict["Skybox"] = SaveMat("Mat_SunnyMeadowSkybox", sky, m =>
        {
            m.SetColor("_ZenithColor", new Color(0.24f, 0.48f, 0.84f));
            m.SetColor("_MidSkyColor", new Color(0.54f, 0.74f, 0.95f));
            m.SetColor("_HorizonColor", new Color(0.84f, 0.91f, 0.98f));
            m.SetColor("_GroundColor", new Color(0.46f, 0.68f, 0.78f));
            m.SetFloat("_CloudCoverage", 0.44f);
        });

        dict["WindGrass"] = SaveMat("Mat_WindSwayMeadowGrass", grass, m =>
        {
            m.SetColor("_RootColor", new Color(0.11f, 0.42f, 0.14f));
            m.SetColor("_TipColor", new Color(0.48f, 0.84f, 0.20f));
            m.SetFloat("_WindSpeed", 2.4f);
            m.SetFloat("_WindStrength", 0.14f);
            m.SetFloat("_WindWaveScale", 0.52f);
        });

        dict["SunlitFoliage"] = SaveMat("Mat_SunlitGhibliFoliage", foliage, m =>
        {
            m.SetColor("_SunlitTopColor", new Color(0.74f, 0.86f, 0.24f));
            m.SetColor("_MidLeafColor", new Color(0.24f, 0.58f, 0.22f));
            m.SetColor("_DeepShadowColor", new Color(0.12f, 0.30f, 0.28f));
            m.SetFloat("_RimStrength", 0.32f);
        });

        dict["LimestoneBrick"] = SaveMat("Mat_PaleLimestoneBrick", brick, m =>
        {
            m.SetColor("_BrickColorA", new Color(0.84f, 0.80f, 0.72f));
            m.SetColor("_BrickColorB", new Color(0.74f, 0.70f, 0.63f));
            m.SetColor("_MortarColor", new Color(0.52f, 0.50f, 0.46f));
            m.SetColor("_ShadowColor", new Color(0.50f, 0.55f, 0.68f));
            m.SetColor("_HighlightColor", new Color(1.0f, 0.98f, 0.92f));
            m.SetColor("_RimColor", new Color(0.95f, 0.94f, 0.85f));
            m.SetFloat("_RimStrength", 0.25f);
            m.SetVector("_BrickScale", new Vector4(0.82f, 1.55f, 0f, 0f));
            m.SetFloat("_MortarWidth", 0.048f);
            m.SetFloat("_BevelStrength", 0.75f);
            m.SetFloat("_SnowAmount", 0f);
        });

        // Slightly deeper aged weathered limestone for church buttresses & lower nave walls
        dict["LimestoneWeathered"] = SaveMat("Mat_WeatheredChurchStone", brick, m =>
        {
            m.SetColor("_BrickColorA", new Color(0.72f, 0.70f, 0.64f));
            m.SetColor("_BrickColorB", new Color(0.60f, 0.59f, 0.54f));
            m.SetColor("_MortarColor", new Color(0.40f, 0.40f, 0.38f));
            m.SetColor("_ShadowColor", new Color(0.42f, 0.48f, 0.62f));
            m.SetColor("_HighlightColor", new Color(0.98f, 0.96f, 0.90f));
            m.SetColor("_RimColor", new Color(0.92f, 0.90f, 0.82f));
            m.SetFloat("_RimStrength", 0.22f);
            m.SetVector("_BrickScale", new Vector4(0.78f, 1.48f, 0f, 0f));
            m.SetFloat("_MortarWidth", 0.052f);
            m.SetFloat("_BevelStrength", 0.82f);
            m.SetFloat("_SnowAmount", 0f);
        });

        dict["ChimneyBrick"] = SaveMat("Mat_RedChimneyBrick", brick, m =>
        {
            m.SetColor("_BrickColorA", new Color(0.62f, 0.30f, 0.24f));
            m.SetColor("_BrickColorB", new Color(0.50f, 0.23f, 0.20f));
            m.SetColor("_MortarColor", new Color(0.32f, 0.25f, 0.24f));
            m.SetColor("_ShadowColor", new Color(0.42f, 0.34f, 0.44f));
            m.SetColor("_HighlightColor", new Color(1.0f, 0.94f, 0.86f));
            m.SetFloat("_RimStrength", 0.2f);
            m.SetVector("_BrickScale", new Vector4(1.6f, 2.8f, 0f, 0f));
            m.SetFloat("_MortarWidth", 0.055f);
            m.SetFloat("_BevelStrength", 0.65f);
            m.SetFloat("_SnowAmount", 0f);
        });

        dict["ChurchSunbeam"] = SaveMat("Mat_ChurchSunbeam", beam, m =>
        {
            m.SetColor("_BeamColor", new Color(1.15f, 0.96f, 0.58f, 0.10f));
            m.SetFloat("_ShimmerSpeed", 0.45f);
        });

        dict["MeadowSoilGrass"] = SaveDayToon("Mat_MeadowGroundGreen", toon, new Color(0.22f, 0.60f, 0.19f), new Color(0.35f, 0.52f, 0.54f), 0.18f, Color.black);
        dict["DirtPath"] = SaveDayToon("Mat_MeadowDirtPath", toon, new Color(0.76f, 0.56f, 0.33f), new Color(0.52f, 0.44f, 0.44f), 0.15f, Color.black);
        dict["CottagePlaster"] = SaveDayToon("Mat_CottagePlaster", toon, new Color(0.92f, 0.91f, 0.86f), new Color(0.56f, 0.60f, 0.72f), 0.20f, Color.black);
        dict["DarkTimber"] = SaveDayToon("Mat_TudorDarkTimber", toon, new Color(0.28f, 0.21f, 0.19f), new Color(0.24f, 0.24f, 0.35f), 0.22f, Color.black);
        dict["WarmTimber"] = SaveDayToon("Mat_WindmillWarmWood", toon, new Color(0.48f, 0.33f, 0.23f), new Color(0.34f, 0.30f, 0.42f), 0.24f, Color.black);
        dict["CottageRoof"] = SaveDayToon("Mat_CottageRoofBrown", toon, new Color(0.38f, 0.23f, 0.21f), new Color(0.26f, 0.22f, 0.34f), 0.22f, Color.black);
        dict["WindmillRoofRed"] = SaveDayToon("Mat_WindmillRoofRed", toon, new Color(0.74f, 0.31f, 0.24f), new Color(0.44f, 0.26f, 0.36f), 0.25f, Color.black);
        dict["WindmillSail"] = SaveDayToon("Mat_WindmillSailCloth", toon, new Color(0.78f, 0.82f, 0.88f), new Color(0.50f, 0.56f, 0.68f), 0.22f, Color.black);
        dict["MeadowRock"] = SaveDayToon("Mat_MeadowRock", toon, new Color(0.62f, 0.64f, 0.66f), new Color(0.42f, 0.48f, 0.60f), 0.20f, Color.black);
        dict["MeadowStream"] = SaveDayToon("Mat_MeadowStreamBlue", toon, new Color(0.45f, 0.74f, 0.92f), new Color(0.38f, 0.60f, 0.82f), 0.65f, new Color(0.12f, 0.25f, 0.35f));
        dict["MeadowHillMid"] = SaveDayToon("Mat_MeadowHillMid", toon, new Color(0.32f, 0.62f, 0.30f), new Color(0.34f, 0.52f, 0.58f), 0.15f, Color.black);
        dict["MeadowHillFar"] = SaveDayToon("Mat_MeadowHillFar", toon, new Color(0.42f, 0.60f, 0.54f), new Color(0.40f, 0.54f, 0.66f), 0.10f, Color.black);
        dict["CozyWindowGlow"] = SaveDayToon("Mat_CottageWindowGlow", toon, new Color(1.0f, 0.88f, 0.50f), new Color(0.8f, 0.65f, 0.3f), 0.3f, new Color(2.4f, 1.75f, 0.65f));
        dict["GoldenGraceHDR"] = SaveDayToon("Mat_GoldenGraceHDR", toon, new Color(1.0f, 0.90f, 0.45f), new Color(0.9f, 0.65f, 0.2f), 0.8f, new Color(4.5f, 3.0f, 0.85f));

        return dict;
    }

    private static Material SaveDayToon(string fileName, Shader shader, Color baseCol, Color shadowCol, float rimStrength, Color hdrEmission)
    {
        return SaveMat(fileName, shader, m =>
        {
            m.SetColor("_BaseColor", baseCol);
            m.SetColor("_ShadowColor", shadowCol);
            m.SetColor("_HighlightColor", new Color(1.0f, 0.98f, 0.92f));
            m.SetColor("_RimColor", new Color(0.95f, 0.98f, 0.88f));
            m.SetFloat("_RimStrength", rimStrength);
            m.SetFloat("_ToonThreshold", 0.04f);
            m.SetFloat("_ToonSmoothness", 0.18f);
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
    // PROCEDURAL MESHES (Slender Multi-Blade Grass Tufts + Pointed Gothic Church Arches!)
    // -------------------------------------------------------------------------
    private static Dictionary<string, Mesh> GenerateAllMeadowMeshes()
    {
        var dict = new Dictionary<string, Mesh>();
        dict["MeadowGrassField"] = SaveMesh("Meadow_GrassAndFlowers", CreateSlenderTuftGrassAndFlowersMesh());
        dict["GothicArch"] = SaveMesh("Meadow_ChurchGothicArch", CreateGothicPointedArchMesh());
        dict["FlutedChurchPillar"] = SaveMesh("Meadow_LimestonePillar", CreatePillarMesh());
        dict["RuinBlock"] = SaveMesh("Meadow_RuinBlock", CreateChamferedBlockMesh());
        dict["WoodenCrate"] = SaveMesh("Meadow_WoodenCrate", CreateChamferedBlockMesh());
        dict["TrainingPost"] = SaveMesh("Meadow_TrainingPost", CreateTrainingPostMesh());
        dict["GraceFlame"] = SaveMesh("Meadow_GraceFlame", CreateLatheMesh(6, new[] { 0f, 0.35f, 0.72f, 1.0f }, new[] { 0.01f, 0.42f, 0.24f, 0.001f }, false, false));
        dict["WindmillTower"] = SaveMesh("Meadow_WindmillTower", CreateLatheMesh(8, new[] { 0f, 1.0f }, new[] { 1.0f, 0.68f }, true, true));
        dict["RoofCone"] = SaveMesh("Meadow_RoofCone", CreateLatheMesh(8, new[] { 0f, 1.0f }, new[] { 1.0f, 0.001f }, true, false));
        dict["LeafBlob"] = SaveMesh("Meadow_LeafBlob", CreateFacetedSphereMesh(1.0f, 2, 0.16f, 71));
        dict["MeadowBoulder"] = SaveMesh("Meadow_Boulder", CreateFacetedSphereMesh(1.0f, 1, 0.25f, 19));
        dict["RollingHill"] = SaveMesh("Meadow_RollingHill", CreateLatheMesh(12, new[] { 0f, 0.45f, 0.82f, 1.0f }, new[] { 1.0f, 0.82f, 0.48f, 0.001f }, true, false));
        dict["DistantPine"] = SaveMesh("Meadow_DistantPine", CreateLatheMesh(6, new[] { 0f, 1.6f, 1.15f, 2.8f, 2.35f, 4.2f }, new[] { 1.3f, 0.35f, 1.05f, 0.28f, 0.78f, 0.001f }, true, false));
        return dict;
    }

    /// <summary>
    /// Builds a single high-craft batched mesh of ~18,000 slender, curved multi-blade grass tufts
    /// and ~900 delicate cornflower-blue & white daisy wildflowers across the 100m meadow!
    /// </summary>
    private static Mesh CreateSlenderTuftGrassAndFlowersMesh()
    {
        var verts = new List<Vector3>(98000);
        var norms = new List<Vector3>(98000);
        var uvs = new List<Vector2>(98000);
        var cols = new List<Color>(98000);
        var tris = new List<int>(125000);

        var rng = new System.Random(2027);

        void AddSlenderBlade(Vector3 pos, float height, float width, float yawRad, float archBend, Color tint)
        {
            int idx = verts.Count;
            float cx = Mathf.Cos(yawRad);
            float sz = Mathf.Sin(yawRad);
            Vector3 right = new Vector3(cx, 0f, sz) * (width * 0.5f);
            Vector3 curve = new Vector3(-sz, 0f, cx) * archBend;

            // Graceful 5-vertex slender curved anime grass blade (tapers sharply to a needle tip!)
            Vector3 v0 = pos - right;
            Vector3 v1 = pos + right;
            Vector3 v2 = pos - right * 0.52f + Vector3.up * (height * 0.54f) + curve * 0.30f;
            Vector3 v3 = pos + right * 0.52f + Vector3.up * (height * 0.54f) + curve * 0.30f;
            Vector3 v4 = pos + Vector3.up * height + curve;

            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3); verts.Add(v4);
            for (int k = 0; k < 5; k++) norms.Add(Vector3.up);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 0.54f)); uvs.Add(new Vector2(1f, 0.54f));
            uvs.Add(new Vector2(0.5f, 1f));

            Color gc = new Color(tint.r, tint.g, tint.b, 1f);
            for (int k = 0; k < 5; k++) cols.Add(gc);

            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
            tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
        }

        void AddDelicateFlower(Vector3 pos, float stemH, float headSize, Color petalCol)
        {
            AddSlenderBlade(pos, stemH, 0.026f, (float)(rng.NextDouble() * 6.28), 0.07f, new Color(0.84f, 0.96f, 0.84f));

            Vector3 head = pos + Vector3.up * stemH + new Vector3(0.03f, 0.01f, 0f);
            Color fc = new Color(petalCol.r, petalCol.g, petalCol.b, 0f);

            // Delicate 3-plane star blossom (reads crisp and flower-like, never boxy!)
            for (int p = 0; p < 2; p++)
            {
                int idx = verts.Count;
                float a = p * Mathf.PI * 0.5f + (float)(rng.NextDouble() * 0.9);
                Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * headSize;
                Vector3 u = Vector3.up * (headSize * 0.85f);

                verts.Add(head - r - u * 0.4f);
                verts.Add(head + r - u * 0.4f);
                verts.Add(head + r + u * 0.55f);
                verts.Add(head - r + u * 0.55f);
                for (int k = 0; k < 4; k++) { norms.Add(Vector3.up); cols.Add(fc); }
                uvs.Add(new Vector2(0f, 0.88f)); uvs.Add(new Vector2(1f, 0.88f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));

                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
            }
        }

        // 5,400 natural meadow clumps × 3–4 slender blades = ~18,000 sleek swaying grass blades!
        int clumpCount = 5400;
        for (int c = 0; c < clumpCount; c++)
        {
            float cx = Mathf.Lerp(-48f, 52f, (float)rng.NextDouble());
            float cz = Mathf.Lerp(-10.5f, 16.0f, (float)rng.NextDouble());

            // Natural dirt footpath clearing along Z = 0
            if (cx < 14.5f && Mathf.Abs(cz) < 0.82f && rng.NextDouble() < 0.88) continue;
            // Inside the Ruined Church stone floor: only let stray grass tufts sprout near the cracked edges!
            if (cx > 15.6f && cx < 37.2f && cz > -2.8f && cz < 4.5f && rng.NextDouble() < 0.84) continue;
            // Keep clear of Tudor cottage interiors
            if (cx > -23.5f && cx < -15.5f && cz > 3.6f && cz < 9.6f) continue;
            if (cx > -42.0f && cx < -35.0f && cz > 6.5f && cz < 11.8f) continue;

            float baseY = (cx > 15.2f && cx < 37.8f && cz > -3.4f && cz < 5.0f) ? 0.14f : 0f;
            int bladesInClump = 3 + (rng.Next(0, 2)); // 3 or 4 slender blades fanning organically per tuft!
            float clumpShade = 0.82f + (float)rng.NextDouble() * 0.34f;
            float baseYaw = (float)(rng.NextDouble() * Mathf.PI * 2.0);

            for (int b = 0; b < bladesInClump; b++)
            {
                float ox = ((float)rng.NextDouble() - 0.5f) * 0.24f;
                float oz = ((float)rng.NextDouble() - 0.5f) * 0.24f;
                float h = Mathf.Lerp(0.38f, 0.88f, (float)rng.NextDouble());
                if (Mathf.Abs(cz) < 1.8f) h *= 0.65f; // Crisp readability near player's boots
                float w = Mathf.Lerp(0.044f, 0.084f, (float)rng.NextDouble()); // Slender, fine blades!
                float yaw = baseYaw + b * 1.45f + ((float)rng.NextDouble() - 0.5f) * 0.6f;
                float arch = Mathf.Lerp(0.10f, 0.28f, (float)rng.NextDouble());

                AddSlenderBlade(new Vector3(cx + ox, baseY, cz + oz), h, w, yaw, arch, new Color(clumpShade, clumpShade, clumpShade));
            }
        }

        // 900 delicate wildflowers (cornflower blue, sky blue, white daisy, golden buttercup)
        Color cornflowerBlue = new Color(0.14f, 0.40f, 1.0f, 0f);
        Color skyBlue = new Color(0.34f, 0.64f, 1.0f, 0f);
        Color daisyWhite = new Color(1.0f, 0.99f, 0.93f, 0f);
        Color buttercup = new Color(1.0f, 0.86f, 0.22f, 0f);

        for (int f = 0; f < 900; f++)
        {
            float fx = Mathf.Lerp(-46f, 50f, (float)rng.NextDouble());
            float fz = Mathf.Lerp(-9.8f, 14.0f, (float)rng.NextDouble());
            if (Mathf.Abs(fz) < 0.95f) continue;
            if (fx > 15.6f && fx < 37.2f && fz > -2.8f && fz < 4.5f && rng.NextDouble() < 0.85) continue;
            if (fx > -23.5f && fx < -15.5f && fz > 3.6f && fz < 9.6f) continue;

            float baseY = (fx > 15.2f && fx < 37.8f && fz > -3.4f && fz < 5.0f) ? 0.14f : 0f;
            double roll = rng.NextDouble();
            Color col = roll < 0.55 ? cornflowerBlue : (roll < 0.74 ? skyBlue : (roll < 0.92 ? daisyWhite : buttercup));
            float stemH = Mathf.Lerp(0.34f, 0.72f, (float)rng.NextDouble());
            float size = Mathf.Lerp(0.068f, 0.118f, (float)rng.NextDouble()); // Finer, daintier blossoms!
            AddDelicateFlower(new Vector3(fx, baseY, fz), stemH, size, col);
        }

        Mesh mesh = new Mesh { name = "Meadow_GrassAndFlowers" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Pointed Gothic Lancet Arch for the Elden Ring-style Ruined Church!
    private static Mesh CreateGothicPointedArchMesh()
    {
        int segs = 10;
        Vector2[] innerPts = new Vector2[segs + 1];
        Vector2[] outerPts = new Vector2[segs + 1];

        for (int i = 0; i <= segs; i++)
        {
            float t = (float)i / segs;
            float x = Mathf.Lerp(-0.5f, 0.5f, t);
            float distFromCenter = Mathf.Abs(t - 0.5f) * 2f;
            float innerY = 0.74f * (1f - Mathf.Pow(distFromCenter, 1.55f));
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

            AddQuad(i0F, o0F, o1F, i1F);
            AddQuad(i1B, o1B, o0B, i0B);
            AddQuad(o0F, o0B, o1B, o1F);
            AddQuad(i0B, i0F, i1F, i1B);
        }

        AddQuad(new Vector3(-0.5f, 0f, zB), new Vector3(-0.5f, 1f, zB), new Vector3(-0.5f, 1f, zF), new Vector3(-0.5f, 0f, zF));
        AddQuad(new Vector3(0.5f, 0f, zF), new Vector3(0.5f, 1f, zF), new Vector3(0.5f, 1f, zB), new Vector3(0.5f, 0f, zB));

        return BuildFlatShadedMesh(rawVerts, rawTris);
    }

    private static Mesh CreatePillarMesh()
    {
        float[] h = { 0f, 0.30f, 0.50f, 2.45f, 2.65f, 3.0f };
        float[] r = { 0.72f, 0.72f, 0.50f, 0.48f, 0.70f, 0.70f };
        return CreateLatheMesh(8, h, r, true, true);
    }

    private static Mesh CreateChamferedBlockMesh()
    {
        float[] h = { -0.5f, -0.43f, 0.43f, 0.5f };
        float[] r = { 0.60f, 0.69f, 0.69f, 0.60f };
        return CreateLatheMesh(4, h, r, true, true, Mathf.PI * 0.25f);
    }

    private static Mesh CreateTrainingPostMesh()
    {
        float[] h = { 0f, 0.25f, 0.38f, 1.15f, 1.28f, 1.72f, 1.85f, 2.22f, 2.38f };
        float[] r = { 0.48f, 0.48f, 0.22f, 0.24f, 0.56f, 0.58f, 0.24f, 0.34f, 0.20f };
        return CreateLatheMesh(6, h, r, true, true);
    }

    private static Mesh CreateLatheMesh(int sides, float[] heights, float[] radii, bool capBottom, bool capTop, float angleOffsetRad = 0f)
    {
        var rawVerts = new List<Vector3>();
        var rawTris = new List<int>();
        int ringCount = heights.Length;

        for (int r = 0; r < ringCount; r++)
            for (int s = 0; s < sides; s++)
            {
                float ang = angleOffsetRad + (s / (float)sides) * Mathf.PI * 2f;
                rawVerts.Add(new Vector3(Mathf.Cos(ang) * radii[r], heights[r], Mathf.Sin(ang) * radii[r]));
            }

        for (int r = 0; r < ringCount - 1; r++)
        {
            int rowA = r * sides, rowB = (r + 1) * sides;
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                rawTris.Add(rowA + s); rawTris.Add(rowB + s); rawTris.Add(rowA + next);
                rawTris.Add(rowA + next); rawTris.Add(rowB + s); rawTris.Add(rowB + next);
            }
        }

        if (capBottom)
        {
            int c = rawVerts.Count;
            rawVerts.Add(new Vector3(0f, heights[0], 0f));
            for (int s = 0; s < sides; s++) { rawTris.Add(c); rawTris.Add(s); rawTris.Add((s + 1) % sides); }
        }
        if (capTop)
        {
            int topRow = (ringCount - 1) * sides;
            int c = rawVerts.Count;
            rawVerts.Add(new Vector3(0f, heights[ringCount - 1], 0f));
            for (int s = 0; s < sides; s++) { rawTris.Add(c); rawTris.Add(topRow + (s + 1) % sides); rawTris.Add(topRow + s); }
        }

        return BuildFlatShadedMesh(rawVerts, rawTris);
    }

    private static Mesh CreateFacetedSphereMesh(float radius, int subdivisions, float jitter, int seed)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var verts = new List<Vector3>
        {
            new Vector3(-1, t, 0).normalized, new Vector3(1, t, 0).normalized,
            new Vector3(-1, -t, 0).normalized, new Vector3(1, -t, 0).normalized,
            new Vector3(0, -1, t).normalized, new Vector3(0, 1, t).normalized,
            new Vector3(0, -1, -t).normalized, new Vector3(0, 1, -t).normalized,
            new Vector3(t, 0, -1).normalized, new Vector3(t, 0, 1).normalized,
            new Vector3(-t, 0, -1).normalized, new Vector3(-t, 0, 1).normalized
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
            var cache = new Dictionary<long, int>();
            var newTris = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = Mid(a, b, verts, cache), bc = Mid(b, c, verts, cache), ca = Mid(c, a, verts, cache);
                newTris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            tris = newTris;
        }

        var rng = new System.Random(seed);
        for (int i = 0; i < verts.Count; i++)
            verts[i] *= radius * (1f + (float)(rng.NextDouble() * 2.0 - 1.0) * jitter);

        return BuildFlatShadedMesh(verts, tris);
    }

    private static int Mid(int i1, int i2, List<Vector3> verts, Dictionary<long, int> cache)
    {
        long key = ((long)Mathf.Min(i1, i2) << 32) + Mathf.Max(i1, i2);
        if (cache.TryGetValue(key, out int idx)) return idx;
        idx = verts.Count;
        verts.Add((verts[i1] + verts[i2]).normalized);
        cache[key] = idx;
        return idx;
    }

    private static Mesh BuildFlatShadedMesh(List<Vector3> rawVerts, List<int> rawTris)
    {
        int count = rawTris.Count;
        Vector3[] verts = new Vector3[count], norms = new Vector3[count];
        Vector2[] uvs = new Vector2[count];
        Color[] cols = new Color[count];
        int[] tris = new int[count];

        for (int i = 0; i < count; i += 3)
        {
            Vector3 v0 = rawVerts[rawTris[i]], v1 = rawVerts[rawTris[i + 1]], v2 = rawVerts[rawTris[i + 2]];
            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0).normalized;
            if (n.sqrMagnitude < 0.0001f) n = Vector3.up;
            float shade = 0.94f + 0.10f * Mathf.Abs(Mathf.Sin(v0.x * 11f + v1.y * 7f + v2.z * 5f));
            Color c = new Color(shade, shade, shade, 1f);

            verts[i] = v0; verts[i + 1] = v1; verts[i + 2] = v2;
            norms[i] = n; norms[i + 1] = n; norms[i + 2] = n;
            uvs[i] = new Vector2(0, 0); uvs[i + 1] = new Vector2(1, 0); uvs[i + 2] = new Vector2(0.5f, 1);
            cols[i] = c; cols[i + 1] = c; cols[i + 2] = c;
            tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
        }

        Mesh m = new Mesh();
        m.vertices = verts; m.normals = norms; m.uv = uvs; m.colors = cols; m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    private static Mesh SaveMesh(string name, Mesh mesh)
    {
        mesh.name = name;
        string path = $"{MeshDir}/{name}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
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

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Environment"))
            AssetDatabase.CreateFolder("Assets", "_Environment");
        if (!AssetDatabase.IsValidFolder(MeshDir))
            AssetDatabase.CreateFolder("Assets/_Environment", "MeadowMeshes");
        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/_Environment", "MeadowMaterials");
    }
}
#endif
