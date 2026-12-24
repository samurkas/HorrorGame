using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the game's own sounds. Short effects are unpacked when the scene loads, so the first footstep
/// or slam plays at once instead of waiting for the disk; long loops and speech stay compressed in memory.
/// </summary>
public class AudioImportRules : AssetPostprocessor
{
    private const string AudioRoot = "Assets/_Project/Audio/";
    private const long LongFileBytes = 260 * 1024;   // about 11 seconds of the MP3 files written by Tools/prepare_audio.py

    public override uint GetVersion() => 1;

    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(AudioRoot)) return;
        AudioImporter importer = (AudioImporter)assetImporter;
        bool isLong = assetPath.Contains("/Voice/") || assetPath.Contains("_loop.") || new FileInfo(assetPath).Length > LongFileBytes && assetPath.EndsWith(".mp3");

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = isLong ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.85f;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = false;
    }
}
