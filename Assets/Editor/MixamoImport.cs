using UnityEditor;
using UnityEngine;

// Import settings for the Mixamo characters and clips, applied to every model under
// Resources/characters and Resources/anims.
//
// The two that matter: no materials and therefore no embedded textures, because 94%
// of Remy's file is PNG maps that the flat-colour kit swap makes redundant, and
// Humanoid, so the clips retarget between the two bodies.
public class MixamoImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        bool isCharacter = assetPath.Contains("/Resources/characters/");
        bool isClip = assetPath.Contains("/Resources/anims/");
        if (!isCharacter && !isClip) return;

        ModelImporter mi = (ModelImporter)assetImporter;

        // No materials, no textures. The kit colour comes from materials built at
        // runtime against the submesh list, not from the texture maps.
        // Materials by description, not ImportStandard: the description carries the
        // slot names (Topmat, Bottommat, Bodymat, Shoesmat) which is how the kit is
        // recoloured, and it does not drag the embedded PNG maps in with it. With no
        // materials at all Unity collapsed Remy's seven parts into one submesh and the
        // whole man got one colour.
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = isClip;
        mi.animationCompression = ModelImporterAnimationCompression.Optimal;
        mi.resampleCurves = true;

        mi.importCameras = false;
        mi.importLights = false;
        mi.importBlendShapes = false;
        mi.importVisibility = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.None;
        mi.weldVertices = true;
        mi.optimizeMeshPolygons = true;
        mi.optimizeMeshVertices = true;
        mi.meshCompression = ModelImporterMeshCompression.Medium;
        mi.isReadable = false;
        mi.generateSecondaryUV = false;
    }
}
