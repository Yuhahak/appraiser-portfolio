using System.IO;
using UnityEditor;
using UnityEngine;

public class WebGLSpriteOptimizer : Editor
{
    const TextureImporterFormat WebGLFormat = TextureImporterFormat.ASTC_8x8; // 최소 메모리 포맷
    const int DefaultMaxSize = 512;
    const int BgMaxSize = 1024; // 파일명에 BG가 붙은 배경 텍스처

    [MenuItem("Tools/Optimize ASTC_8x8, 512 Size Sprites for WebGL", false, 1)]
    public static void OptimizeSprites()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D"); // PNG 포함 Texture 전부 검색

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

            if (importer == null)
                continue;

            // Sprite (2D and UI) 타입인지 검사
            if (importer.textureType == TextureImporterType.Sprite)
            {
                string fileName = Path.GetFileNameWithoutExtension(path);
                int maxSize = fileName.ToUpperInvariant().Contains("BG") ? BgMaxSize : DefaultMaxSize;

                var settings = importer.GetPlatformTextureSettings("WebGL");
                settings.overridden = true;
                settings.format = WebGLFormat;
                settings.maxTextureSize = maxSize;

                importer.SetPlatformTextureSettings(settings);
                EditorUtility.SetDirty(importer);

                Debug.Log($"✅ Optimized Sprite: {path} → {WebGLFormat}, MaxSize={maxSize}");
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("🎉 WebGL Sprite Optimization Complete!");
    }
}