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

    // Materials are created at runtime with Shader.Find, and a shader that is not
    // in the build renders magenta. Push every shader we ask for into the always
    // included list before building, so the APK can never draw a missing shader.
    // Standard is deliberately NOT here. Putting it in Always Included compiles
    // the whole Standard variant set and turned a 20 minute build into a 45+
    // minute timeout. It is pulled in by a reference material instead.
    static readonly string[] RuntimeShaders =
    {
        "Particles/Standard Unlit",
        "Skybox/Procedural",
        "Sprites/Default",
        "UI/Default"
    };

    static void EnsureShaders()
    {
        try
        {
            EnsureShadersInner();
        }
        catch (System.Exception ex)
        {
            // A shader-guard failure must not stop a build; it only warns.
            Debug.LogWarning("SHADER_GUARD failed: " + ex.Message);
        }
    }

    static void EnsureShadersInner()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (objs == null || objs.Length == 0)
        {
            Debug.LogWarning("SHADER_GUARD graphics settings not found");
            return;
        }
        var so = new SerializedObject(objs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null)
        {
            Debug.LogWarning("SHADER_GUARD always-included list not found");
            return;
        }
        foreach (var name in RuntimeShaders)
        {
            var sh = Shader.Find(name);
            if (sh == null) { Debug.LogWarning("SHADER_GUARD missing " + name); continue; }
            bool found = false;
            for (int i = 0; i < arr.arraySize; i++)
            {
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { found = true; break; }
            }
            if (!found)
            {
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
                Debug.Log("SHADER_GUARD added " + name);
            }
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    // Pulls the Standard shader into the build through a real material asset,
    // which compiles only the variants that material uses. Cheaper than the
    // always-included list by an order of magnitude.
    static void EnsureMaterials()
    {
        try
        {
            var std = Shader.Find("Standard");
            if (std == null)
            {
                Debug.LogWarning("MAT_GUARD standard shader not found");
                return;
            }
            System.IO.Directory.CreateDirectory("Assets/Resources/mat");
            MakeRef(std, "Assets/Resources/mat/ref_standard.mat", false);
            MakeRef(std, "Assets/Resources/mat/ref_standard_normal.mat", true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("MAT_GUARD failed: " + ex.Message);
        }
    }

    static void MakeRef(Shader std, string path, bool withNormal)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var m = new Material(std);
        m.name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (withNormal)
        {
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/tex/asphalt_nor.jpg");
            if (n != null)
            {
                m.SetTexture("_BumpMap", n);
                m.EnableKeyword("_NORMALMAP");
            }
        }
        AssetDatabase.CreateAsset(m, path);
        Debug.Log("MAT_GUARD created " + path + " normal=" + withNormal);
    }

    public static void Build()
    {
        EnsureShaders();
        EnsureMaterials();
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
        // ABI. The delivery APK is ARM64 only: his phone is ARM64, and the
        // x86_64 half exists only for the emulator - it was 26 MB of dead
        // weight in a 58 MB download against Telegram's 50 MB limit. The
        // emulator build asks for x86_64 with BUILD_ABI.
        string abi = System.Environment.GetEnvironmentVariable("BUILD_ABI");
        if (abi == "arm64") PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        else if (abi == "x86_64") PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64;
        else PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        Debug.Log("ABI target=" + PlayerSettings.Android.targetArchitectures);
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);

        // One signing key, so an update installs over the previous build instead
        // of forcing an uninstall first. Unity's default is a debug keystore
        // generated on each machine, which makes every build a different
        // signer - the exact fault the football build had to fix. The key is
        // NOT in this repository, which is public: the job writes it out of the
        // repository's secret store and points KEYSTORE_PATH at it.
        string keystorePath = System.Environment.GetEnvironmentVariable("KEYSTORE_PATH");
        string keystorePass = System.Environment.GetEnvironmentVariable("KEYSTORE_PASS");
        if (string.IsNullOrEmpty(keystorePath) || !File.Exists(keystorePath) || string.IsNullOrEmpty(keystorePass))
        {
            // Refuse rather than ship an APK signed by some other key.
            throw new BuildFailedException("SIGNING KEYSTORE MISSING - refusing to build with a different key");
        }
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = keystorePath;
        PlayerSettings.Android.keystorePass = keystorePass;
        PlayerSettings.Android.keyaliasName = "football";
        PlayerSettings.Android.keyaliasPass = keystorePass;
        Debug.Log("SIGNING keystore from custody: " + keystorePath);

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
