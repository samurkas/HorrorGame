using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Writes the picture of <see cref="IconArt"/> into the project and makes it the game's icon. To use a picture of
/// your own, replace the file at <see cref="IconPath"/> (512 x 512 PNG): an existing file is never drawn over.
/// </summary>
public static class IconBuilder
{
    public const string IconPath = "Assets/_Project/Textures/Icon/Zemheri_Icon.png";
    private const int Size = 512;

    [MenuItem("Zemheri/Build/Game Icon")]
    public static void Build()
    {
        if (!File.Exists(IconPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
            Texture2D picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            picture.LoadRawTextureData(IconArt.Render(Size));
            picture.Apply();
            File.WriteAllBytes(IconPath, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(IconPath);
        }

        if (AssetImporter.GetAtPath(IconPath) is TextureImporter importer
            && (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed))
        {
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (icon == null) { Debug.LogError("[Icon] " + IconPath + " could not be loaded."); return; }
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);   // the default icon of every platform
        AssetDatabase.SaveAssets();
        Debug.Log("[Icon] The game's icon is " + IconPath);
    }

    public static bool IsSet => PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).Any(t => t != null);
}
