using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

// Invoked as: Unity -executeMethod BuildScript.Build -projectPath armageddon
public static class BuildScript
{
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = "Assets/Scenes/Main.unity";

    public static void Build()
    {
        MakeScene();

        string vc = System.Environment.GetEnvironmentVariable("BUILD_VERSION_CODE");
        string vn = System.Environment.GetEnvironmentVariable("BUILD_VERSION_NAME");
        int versionCode = 1;
        if (!string.IsNullOrEmpty(vc)) int.TryParse(vc, out versionCode);

        PlayerSettings.companyName = "Abokoko";
        PlayerSettings.productName = "ARMAGEDDON";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.abokoko.armageddon");
        PlayerSettings.bundleVersion = string.IsNullOrEmpty(vn) ? "1.0.0" : vn;
        PlayerSettings.Android.bundleVersionCode = versionCode;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);

        Directory.CreateDirectory("build");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "build/armageddon.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        Debug.Log($"BUILD_RESULT {s.result} size={s.totalSize} errors={s.totalErrors} out={opts.locationPathName}");
        if (s.result != BuildResult.Succeeded)
        {
            Debug.LogError("BUILD_FAILED " + s.result + " errors=" + s.totalErrors);
            EditorApplication.Exit(1);
        }
    }

    static void MakeScene()
    {
        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var boot = new GameObject("Bootstrap");
        boot.AddComponent<Bootstrap>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }
}
