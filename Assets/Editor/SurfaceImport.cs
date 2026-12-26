using UnityEditor;
namespace Altitude.Editor
{
    public sealed class SurfaceImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if(assetPath.StartsWith("Assets/Altitude/Resources/Canopy/")){
                var foliage=(TextureImporter)assetImporter;
                foliage.alphaIsTransparency=true;
                foliage.mipmapEnabled=true;
                foliage.mipMapsPreserveCoverage=true;
                foliage.alphaTestReferenceValue=.29f;
                foliage.sRGBTexture=true;
                foliage.anisoLevel=4;
                foliage.wrapMode=UnityEngine.TextureWrapMode.Clamp;
                foliage.textureCompression=TextureImporterCompression.CompressedHQ;
                return;
            }
            if(!assetPath.StartsWith("Assets/Altitude/Resources/Surfaces/"))return;
            TextureImporter ti=(TextureImporter)assetImporter;
            ti.sRGBTexture=!(assetPath.EndsWith("N.jpg")||assetPath.EndsWith("R.jpg")||assetPath.EndsWith(".hdr"));
            ti.mipmapEnabled=true;
            ti.anisoLevel=assetPath.EndsWith(".hdr")?1:8;
            ti.textureCompression=TextureImporterCompression.CompressedHQ;
            ti.maxTextureSize=2048;
        }
    }
}
