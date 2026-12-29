using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Creates the whole scene in code, then builds the Android player. No Editor
// window is ever needed.
public static class BuildScript
{
    public static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.09f, 0.15f);
        camGo.transform.position = new Vector3(0f, 3.4f, -8.4f);
        camGo.transform.LookAt(new Vector3(0f, 1.0f, 0f));

        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        var gameGo = new GameObject("Game");
        gameGo.AddComponent<GameBootstrap>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };

        PlayerSettings.productName = "عركة";  // the name he chose; this is the label under the icon
        PlayerSettings.companyName = "Abokoko";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.abokoko.footballtrial");
        // The version code has to rise for every build, otherwise an update cannot
        // be installed over the one already on the phone.
        string vc = System.Environment.GetEnvironmentVariable("BUILD_VERSION_CODE");
        int versionCode = 1;
        if (!string.IsNullOrEmpty(vc) && int.TryParse(vc, out versionCode)) { }
        else versionCode = 1;
        string vn = System.Environment.GetEnvironmentVariable("BUILD_VERSION_NAME");
        PlayerSettings.bundleVersion = string.IsNullOrEmpty(vn) ? "0.1.0" : vn;
        PlayerSettings.Android.bundleVersionCode = versionCode;
        Debug.Log("VERSION code=" + versionCode + " name=" + PlayerSettings.bundleVersion);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        // The file has to fit through a chat upload to his phone, and a 33 MB arm64 APK
        // does not: Telegram takes 50 MB but the hand-off to the person who posts it does
        // not take more than 20. These are the three size levers - strip the engine
        // modules this game never calls, strip managed code that is never reached, and ask
        // IL2CPP to optimise for size rather than speed. None of them changes a rule, a
        // pose or a pixel; the smoke run on the emulator decides whether they stay.
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.High);
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        // One signing key, so an update installs over the previous build instead of
        // forcing an uninstall first. Unity's default is a debug keystore generated
        // on each machine, which is what made every build a different signer.
        // The key is NOT in this repository: the build job writes it out of the
        // repository's secret store and points KEYSTORE_PATH at it.
        string keystorePath = System.Environment.GetEnvironmentVariable("KEYSTORE_PATH");
        string keystorePass = System.Environment.GetEnvironmentVariable("KEYSTORE_PASS");
        if (string.IsNullOrEmpty(keystorePath) || !File.Exists(keystorePath) || string.IsNullOrEmpty(keystorePass))
        {
            // Refuse rather than ship an APK signed by some other key: that is the
            // exact fault that made him uninstall before every update.
            throw new BuildFailedException("SIGNING KEYSTORE MISSING - refusing to build with a different key");
        }
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = keystorePath;
        PlayerSettings.Android.keystorePass = keystorePass;
        PlayerSettings.Android.keyaliasName = "football";
        PlayerSettings.Android.keyaliasPass = keystorePass;
        Debug.Log("SIGNING keystore from custody: " + keystorePath);

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        // Materials are created at runtime with Shader.Find, so the shaders they
        // use must be in the build or every one of them comes out pink.
        // Only the cheap legacy shader: putting Standard in the always-included list
        // makes the editor compile thousands of variants and the build times out.
        EnsureAlwaysIncludedShaders(new[] { "Legacy Shaders/Diffuse", "Diffuse", "Sprites/Default" });

        // Pinned, not inherited. There is no ProjectSettings.asset in this repository,
        // so the colour space was whatever Unity chose when it opened a fresh clone and
        // nobody had ever set it. In Gamma a hex is used directly as the shading value
        // instead of being decoded, so a dark albedo renders about thirteen times
        // brighter than authored: that is why the navy floor arrived as a slate grey,
        // why the cream shorts went tan and why the cool shirts washed pale. Linear is
        // the space every one of those hex values was written for.
        PlayerSettings.colorSpace = ColorSpace.Linear;

        EditorUserBuildSettings.buildAppBundle = false;
        AssetDatabase.SaveAssets();
        Debug.Log("ARCH=" + PlayerSettings.Android.targetArchitectures +
                  " BACKEND=" + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) +
                  " TARGET=" + EditorUserBuildSettings.activeBuildTarget +
                  " ORIENT=" + PlayerSettings.defaultInterfaceOrientation +
                  " COLORSPACE=" + PlayerSettings.colorSpace);

        Directory.CreateDirectory("build");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "build/football.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });

        Debug.Log("BUILD_RESULT=" + report.summary.result + " BYTES=" + report.summary.totalSize);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);

        // The phone build. The dual-arch APK above is what the emulator runs, but
        // x86_64 is dead weight in the file he has to download: his phone is
        // ARM64, and one architecture is both smaller than the channel limit and
        // quicker to install on the device that matters.
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        Debug.Log("ARCH_SHIP=" + PlayerSettings.Android.targetArchitectures);
        Directory.CreateDirectory("build-arm64");
        var ship = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "build-arm64/football-arm64.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        Debug.Log("SHIP_BUILD_RESULT=" + ship.summary.result + " BYTES=" + ship.summary.totalSize);
        if (ship.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    static void EnsureAlwaysIncludedShaders(string[] names)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (assets == null || assets.Length == 0)
        {
            Debug.Log("GRAPHICS_SETTINGS_MISSING");
            return;
        }
        SerializedObject so = new SerializedObject(assets[0]);
        SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
        if (list == null)
        {
            Debug.Log("ALWAYS_INCLUDED_MISSING");
            return;
        }
        for (int n = 0; n < names.Length; n++)
        {
            Shader sh = Shader.Find(names[n]);
            if (sh == null)
            {
                Debug.Log("SHADER_NOT_FOUND " + names[n]);
                continue;
            }
            bool present = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) { present = true; break; }
            }
            if (present) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
            Debug.Log("SHADER_ADDED " + names[n]);
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

}
