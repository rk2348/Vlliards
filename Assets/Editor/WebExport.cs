using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WebExport
{
    [MenuItem("Vlliards/Build/Export Web")]
    public static void Build()
    {
        PlayerSettings.productName = "VLLIARDS";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.initialMemorySize = 64;
        PlayerSettings.WebGL.maximumMemorySize = 1024;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
        string output = Environment.GetEnvironmentVariable("VLLIARDS_WEB_OUTPUT");
        if (string.IsNullOrEmpty(output)) output = Path.GetFullPath("Builds/WebLatest");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/DesktopGame.unity" },
            target = BuildTarget.WebGL,
            locationPathName = output,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Web export failed: " + report.summary.result);
        Debug.Log("VLLIARDS_WEB_EXPORT PASS: " + output + " (" + report.summary.totalSize + " bytes)");
    }
}
