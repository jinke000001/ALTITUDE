using UnityEditor;
using UnityEngine;
namespace Altitude.Editor
{
    public sealed class ActorImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if(!assetPath.StartsWith("Assets/Altitude/Resources/"))return;
            var mi=(ModelImporter)assetImporter;
            mi.importAnimation=false;
            // A single FBX root can be folded into the filename. These measured
            // pivots are used at runtime, including the hip and the chute risers.
            if(assetPath.Contains("/Gliders/"))mi.preserveHierarchy=true;
            mi.importCameras=false;mi.importLights=false;
            mi.isReadable=true;
            mi.bakeAxisConversion=true;
            mi.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation=ModelImporterMaterialLocation.InPrefab;
            mi.materialName=ModelImporterMaterialName.BasedOnMaterialName;
        }
    }
}
