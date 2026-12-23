using UnityEditor;
using UnityEngine;

/// <summary>
/// Pictures dropped into ImportedAssets/Photos keep their own shape. Without this Unity stretches a photo to 1024 x 1024, 2048 x 1024...
/// Only the first import is touched, so later changes in the Inspector stay.
/// </summary>
public class ComicPhotos : AssetPostprocessor
{
    private const string Folder = "Assets/ImportedAssets/Photos/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder) || !assetImporter.importSettingsMissing) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
    }
}
