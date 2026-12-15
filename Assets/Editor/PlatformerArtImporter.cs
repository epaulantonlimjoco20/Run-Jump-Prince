using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Applies the correct import settings to every image the moment it is added to
/// the project, so sprites never arrive pixelated, stretched or wrongly scaled.
///
/// Rules, keyed off the file name:
///   fighter_*.png  -> player frames, 110 PPU, point filtered, white keyed out
///   tile_*.png     -> 9-sliced world tiles, 32 PPU, point filtered
///   bg_*.png       -> parallax layers, 100 PPU, bilinear, repeats
///   everything else-> props and hazards, 32 PPU, point filtered
///
/// Because this runs on import, dropping the real character artwork into
/// Assets/Art/Player with any file name starting in "fighter" is all that is
/// needed to replace the placeholder frames.
/// </summary>
public class PlatformerArtImporter : AssetPostprocessor
{
    private const float TILE_PPU = 32f;
    private const float PLAYER_PPU = 110f;
    private const float BACKGROUND_PPU = 100f;

    // Sliced borders in pixels: left, bottom, right, top.
    // Kept small so thin one-unit platforms still slice cleanly.
    private static readonly System.Collections.Generic.Dictionary<string, Vector4> SlicedBorders =
        new System.Collections.Generic.Dictionary<string, Vector4>
        {
            { "tile_grass", new Vector4(12, 12, 12, 12) },
            { "tile_wood", new Vector4(12, 12, 12, 12) },
            { "tile_ice", new Vector4(12, 12, 12, 12) },
            { "tile_metal", new Vector4(12, 12, 12, 12) },
            { "tile_wall", new Vector4(10, 10, 10, 10) },
            // The sky is a pure vertical ramp, so slicing it to any size is
            // artefact free - and SpriteRenderer.size is only honoured in the
            // Sliced and Tiled draw modes.
            { "bg_sky", new Vector4(8, 8, 8, 8) },
        };

    private void OnPreprocessTexture()
    {
        if (!(assetImporter is TextureImporter importer)) return;

        string name = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        bool isPlayer = name.StartsWith("fighter");
        bool isBackground = name.StartsWith("bg_");

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = isPlayer ? PLAYER_PPU
            : isBackground ? BACKGROUND_PPU
            : TILE_PPU;

        // Crisp pixel art: no mip maps, no compression, point filtering.
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.crunchedCompression = false;
        importer.filterMode = isBackground ? FilterMode.Bilinear : FilterMode.Point;
        importer.wrapMode = isBackground ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.isReadable = false;

        Vector4 border;
        if (SlicedBorders.TryGetValue(name, out border))
        {
            importer.spriteBorder = border;
        }
    }

    /// <summary>
    /// The reference character art is supplied on a flat white background. If an
    /// image arrives with no transparent pixels at all, that white is turned into
    /// transparency here so the sprite composites correctly in game.
    /// </summary>
    private void OnPostprocessTexture(Texture2D texture)
    {
        string name = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        if (!name.StartsWith("fighter")) return;

        Color32[] pixels = texture.GetPixels32();

        bool alreadyTransparent = false;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a < 8)
            {
                alreadyTransparent = true;
                break;
            }
        }

        if (alreadyTransparent) return;   // file already has a proper alpha channel

        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            if (p.r > 232 && p.g > 232 && p.b > 232)
            {
                p.a = 0;
                pixels[i] = p;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
    }

    /// <summary>
    /// Music is decompressed and preloaded so the loop has no gap or click, and
    /// is loaded in the background so the first frame is not delayed.
    /// </summary>
    private void OnPreprocessAudio()
    {
        if (!(assetImporter is AudioImporter importer)) return;

        string extension = Path.GetExtension(assetPath).ToLowerInvariant();
        if (extension != ".wav" && extension != ".mp3" && extension != ".ogg") return;

        importer.loadInBackground = true;
        importer.forceToMono = true;
        importer.defaultSampleSettings = new AudioImporterSampleSettings
        {
            loadType = AudioClipLoadType.DecompressOnLoad,
            compressionFormat = AudioCompressionFormat.PCM,
            preloadAudioData = true,
            quality = 1f
        };
    }
}
