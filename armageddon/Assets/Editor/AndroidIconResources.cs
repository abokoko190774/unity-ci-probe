using System.IO;
using UnityEditor.Android;
using UnityEngine;

// The launcher icon, in Unity 6.
//
// Unity 6 refuses Android resources under Assets/Plugins/Android/res ("Providing
// Android resources in Assets/Plugins/Android/res was removed"), so the icon lives
// outside Assets in ci/androidres/res and is copied into the generated Gradle
// project here - after Unity has written its own icon and before Gradle links.
//
// The files are named app_icon* because that is the resource name Unity's own
// generated manifest points at (android:icon="@mipmap/app_icon"). Naming them
// ic_launcher instead needs a custom manifest, and a custom manifest collides with
// Unity's: the merger stops on application@icon being declared in both. Riding on
// Unity's own reference means no manifest at all, and nothing to disagree about.
//
// app_icon.xml in mipmap-anydpi-v26 wins on API 26+ and gives the adaptive icon
// (background, foreground and the monochrome layer for themed icons); the plain
// app_icon.png in each density is the fallback below that, and app_icon_round.png
// is the pre-masked round icon.
public class AndroidIconResources : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 1000; } }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        string src = Path.Combine(root, "ci/androidres/res");
        if (!Directory.Exists(src))
        {
            Debug.LogWarning("ANDROID_ICON_RES missing " + src);
            return;
        }

        int total = CopyInto(src, Path.Combine(path, "src/main/res"));

        // The app module wins over a library when the same resource exists in both,
        // so if it carries its own res folder the icon has to be written there too
        // or Unity's copy would shadow ours.
        string launcher = Path.Combine(Path.GetDirectoryName(path), "launcher/src/main/res");
        if (Directory.Exists(launcher))
            total += CopyInto(src, launcher);
        else
            Debug.Log("ANDROID_ICON_RES no launcher res folder, library copy only");

        Debug.Log("ANDROID_ICON_RES copied=" + total + " src=" + src);
    }

    static int CopyInto(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        int files = 0;
        foreach (string dir in Directory.GetDirectories(src))
        {
            string target = Path.Combine(dst, Path.GetFileName(dir));
            Directory.CreateDirectory(target);
            foreach (string f in Directory.GetFiles(dir))
            {
                File.Copy(f, Path.Combine(target, Path.GetFileName(f)), true);
                files++;
            }
        }
        return files;
    }
}
