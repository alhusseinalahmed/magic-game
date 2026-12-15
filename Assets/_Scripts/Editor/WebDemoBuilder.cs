#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Configures Unity 6 WebGL settings for GitHub Pages (Gzip + DecompressionFallback,
/// runtime shader preservation, SmallMagicMeadow as Scene 0) and builds a ready-to-host
/// playable web demo into the repository's docs/ directory with right-click support.
/// </summary>
public static class WebDemoBuilder
{
    private const string DemoScenePath = "Assets/Scenes/SmallMagicMeadow.unity";
    private const string OutputDir = "docs";

    private static readonly string[] RuntimeShadersToPreserve =
    {
        "MagicGame/AnimeEnergySlash",
        "MagicGame/AnimeShockwaveDistort",
        "MagicGame/AnimeSoftParticle",
        "MagicGame/AnimeMoltenSeam",
        "MagicGame/AnimeAfterimage",
        "MagicGame/AnimeBurnDissolve",
        "MagicGame/AnimeShieldBarrier",
        "MagicGame/StylizedLowPolyToon",
        "MagicGame/SunlitFoliageToon",
        "MagicGame/WindSwayMeadowGrass",
        "MagicGame/SunnyMeadowSkybox",
        "Universal Render Pipeline/Unlit",
        "Universal Render Pipeline/Particles/Unlit"
    };

    [MenuItem("Magic Game/Configure WebGL Demo Settings")]
    public static void ConfigureWebSettings()
    {
        var target = NamedBuildTarget.WebGL;

        // 1. Set SmallMagicMeadow as the starting scene in Build Settings
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(DemoScenePath, true)
        };

        // 2. Preserve all Shader.Find(...) VFX & environment shaders in GraphicsSettings
        EnsureAlwaysIncludedShaders();

        // 3. Configure WebGL PlayerSettings for GitHub Pages (static hosting without custom Content-Encoding headers)
        PlayerSettings.productName = "Magic Game";
        PlayerSettings.defaultWebScreenWidth = 1280;
        PlayerSettings.defaultWebScreenHeight = 720;
        PlayerSettings.runInBackground = true;
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.stripUnusedMeshComponents = false; // Keep mesh readability for MeshSlicer!
        PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Low);
        PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
        PlayerSettings.WebGL.initialMemorySize = 64;
        PlayerSettings.WebGL.maximumMemorySize = 2048;

        UnityEditor.WebGL.UserBuildSettings.codeOptimization =
            UnityEditor.WebGL.WasmCodeOptimization.RuntimeSpeed;

        AssetDatabase.SaveAssets();

        Debug.Log(
            "[WebDemoBuilder] WebGL demo settings applied & saved:\n"
            + $"  scene[0] = {DemoScenePath}\n"
            + $"  compressionFormat = {PlayerSettings.WebGL.compressionFormat}\n"
            + $"  decompressionFallback = {PlayerSettings.WebGL.decompressionFallback}\n"
            + $"  managedStrippingLevel = {PlayerSettings.GetManagedStrippingLevel(target)}\n"
            + $"  initialMemorySize = {PlayerSettings.WebGL.initialMemorySize} MB\n"
            + $"  codeOptimization = {UnityEditor.WebGL.UserBuildSettings.codeOptimization}");
    }

    [MenuItem("Magic Game/Build WebGL Demo (GitHub Pages -> docs)")]
    public static BuildReport BuildWebDemo()
    {
        ConfigureWebSettings();

        string fullOutputDir = Path.GetFullPath(OutputDir);
        if (Directory.Exists(fullOutputDir))
        {
            // Clean old Build/TemplateData artifacts while keeping docs/ intact
            string buildSub = Path.Combine(fullOutputDir, "Build");
            if (Directory.Exists(buildSub)) Directory.Delete(buildSub, true);
        }
        else
        {
            Directory.CreateDirectory(fullOutputDir);
        }

        var buildOptions = new BuildPlayerOptions
        {
            scenes = new[] { DemoScenePath },
            locationPathName = fullOutputDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            PatchIndexHtmlForMagicGame(fullOutputDir);
            Debug.Log($"[WebDemoBuilder] WebGL build SUCCEEDED! Output: {fullOutputDir} | Total Size: {summary.totalSize / (1024f * 1024f):F2} MB | Time: {summary.totalTime.TotalSeconds:F1}s");
        }
        else
        {
            Debug.LogError($"[WebDemoBuilder] WebGL build FAILED: {summary.result} (Errors: {summary.totalErrors})");
        }

        return report;
    }

    private static void EnsureAlwaysIncludedShaders()
    {
        var graphicsSettingsObj = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
        if (graphicsSettingsObj == null) return;

        var so = new SerializedObject(graphicsSettingsObj);
        var arrayProp = so.FindProperty("m_AlwaysIncludedShaders");
        if (arrayProp == null) return;

        var existing = new HashSet<Shader>();
        for (int i = 0; i < arrayProp.arraySize; i++)
        {
            Shader s = arrayProp.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (s != null) existing.Add(s);
        }

        int added = 0;
        foreach (string shaderName in RuntimeShadersToPreserve)
        {
            Shader s = Shader.Find(shaderName);
            if (s != null && !existing.Contains(s))
            {
                int idx = arrayProp.arraySize;
                arrayProp.InsertArrayElementAtIndex(idx);
                arrayProp.GetArrayElementAtIndex(idx).objectReferenceValue = s;
                existing.Add(s);
                added++;
            }
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(graphicsSettingsObj);
        Debug.Log($"[WebDemoBuilder] Always Included Shaders verified ({added} added, {existing.Count} total).");
    }

    /// <summary>
    /// Enhances Unity's generated index.html so Right-Click Cleave/Aard never triggers the
    /// browser context menu, and frames the playable demo with a clean dark UI & controls strip.
    /// </summary>
    private static void PatchIndexHtmlForMagicGame(string outputDir)
    {
        string indexPath = Path.Combine(outputDir, "index.html");
        if (!File.Exists(indexPath)) return;

        string html = File.ReadAllText(indexPath);

        // 1. Prevent browser context menu on right-click over the canvas so Right-Click spells work seamlessly
        const string letCanvasHook = "let canvas = document.querySelector(\"#unity-canvas\");";
        const string varCanvasHook = "var canvas = document.querySelector(\"#unity-canvas\");";
        if (!html.Contains("contextmenu"))
        {
            if (html.Contains(letCanvasHook))
                html = html.Replace(letCanvasHook, letCanvasHook + "\n      canvas.addEventListener(\"contextmenu\", function(e) { e.preventDefault(); });");
            else if (html.Contains(varCanvasHook))
                html = html.Replace(varCanvasHook, varCanvasHook + "\n      canvas.addEventListener(\"contextmenu\", function(e) { e.preventDefault(); });");
        }

        // 2. Give the page a clean dark background & crisp controls footer below the canvas
        if (html.Contains("</head>") && !html.Contains("magic-demo-style"))
        {
            string customCss = @"
    <style id=""magic-demo-style"">
      html, body { background: #0d111a; color: #eef2f7; font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif; margin: 0; padding: 0; }
      #unity-container.unity-desktop { position: relative !important; left: auto !important; top: auto !important; transform: none !important; margin: 18px auto 0 auto !important; width: 1280px; max-width: calc(100vw - 24px); }
      #unity-canvas { width: 100% !important; height: auto !important; aspect-ratio: 16 / 9; border-radius: 10px; box-shadow: 0 18px 48px rgba(0,0,0,0.55); }
      #unity-build-title { color: #ffd97d !important; font-weight: 700; }
      #magic-controls-bar {
        max-width: 1280px; margin: 14px auto 28px auto; padding: 12px 18px;
        background: rgba(255,255,255,0.06); border: 1px solid rgba(255,217,125,0.25);
        border-radius: 10px; font-size: 13px; line-height: 1.7; text-align: center;
      }
      #magic-controls-bar b { color: #ffd97d; }
      #magic-controls-bar span.sep { color: rgba(255,255,255,0.3); margin: 0 8px; }
    </style>
  </head>";
            html = html.Replace("</head>", customCss);
        }

        if (html.Contains("</body>") && !html.Contains("magic-controls-bar"))
        {
            string controlsHtml = @"
    <div id=""magic-controls-bar"">
      <b>A / D</b> Run <span class=""sep"">|</span>
      <b>Space</b> Jump / Double Jump / Wall-Jump <span class=""sep"">|</span>
      <b>Hold S/C + Space</b> Super Charge Jump <span class=""sep"">|</span>
      <b>S (in Air)</b> Rocket Ground-Slam <span class=""sep"">|</span>
      <b>1 / 2 + Hold Right-Click</b> Cleave / Aard <span class=""sep"">|</span>
      <b>G</b> Next Wave <span class=""sep"">|</span>
      <b>R</b> Respawn <span class=""sep"">|</span>
      <b>Esc / P</b> Pause &amp; Controls
    </div>
  </body>";
            html = html.Replace("</body>", controlsHtml);
        }

        File.WriteAllText(indexPath, html);
    }
}
#endif
