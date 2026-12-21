using UnityEditor;
using UnityEngine;

/// <summary>
/// 让 Resources/Art 下的图片按“清晰模式”导入：不压缩、不生成 mipmap。
/// 默认的自动压缩会把卡通描边压糊。
/// </summary>
public class ArtImportSettings : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string p = assetPath.Replace("\\", "/");
        if (!p.Contains("/Resources/Art/")) return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 2048;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
    }

    [MenuItem("Tools/反向塔防/⑤ 重新导入图片（清晰模式）", false, 5)]
    public static void ReimportArt()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Art"))
        {
            Debug.LogWarning("[反向塔防] 还没有 Assets/Resources/Art 目录");
            return;
        }

        AssetDatabase.ImportAsset("Assets/Resources/Art",
            ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        Debug.Log("[反向塔防] 图片已按清晰模式重新导入");
    }
}
