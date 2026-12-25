using System.IO;
using UnityEditor.Android;
using UnityEngine;

// Unity 6 refuses to take Android resources from Assets/Plugins/Android/res - the
// build stops with "Providing Android resources in Assets/Plugins/Android/res was
// removed, please move your resources to an AAR or an Android Library". The icon
// cannot go in an AAR without turning a picture into a plugin, so the resources
// live outside Assets (ci/androidres/res) and are copied into the generated Gradle
// project here, after Unity has written its own icon and before Gradle links it.
// That overwrite is the point: it replaces the default Unity icon in the same
// folders the manifest already points at, and adds the anydpi-v26 adaptive pair.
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
        string dst = Path.Combine(path, "src/main/res");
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
        Debug.Log("ANDROID_ICON_RES copied=" + files + " src=" + src + " dst=" + dst);
    }
}
