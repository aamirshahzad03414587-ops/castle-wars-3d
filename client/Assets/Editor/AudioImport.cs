using UnityEditor;
using UnityEngine;

/// <summary>
/// M14: import settings for the synthesised sound in Resources/Audio. Everything is mono Vorbis at 22 kHz; the music
/// and the city ambience stay compressed in memory (they are long), the one-shots decompress on load (they are tiny).
/// </summary>
public class AudioImport : AssetPostprocessor
{
    // bump to reimport the clips after a settings change
    public override uint GetVersion() => 2;

    private void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Audio/")) return;
        var importer = (AudioImporter)assetImporter;
        bool loop = assetPath.Contains("music_") || assetPath.Contains("_ambience");
        importer.forceToMono = true;
        // keep the mix (the click is meant to be quieter than the fanfare): "normalize" has no C# property, so set it serialised
        var so = new SerializedObject(importer);
        var norm = so.FindProperty("normalize") ?? so.FindProperty("m_Normalize");
        if (norm != null && norm.boolValue) { norm.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        importer.loadInBackground = loop;
        var settings = new AudioImporterSampleSettings
        {
            loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
            compressionFormat = AudioCompressionFormat.Vorbis,
            quality = loop ? 0.35f : 0.5f,
            sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
            sampleRateOverride = 22050,
            preloadAudioData = !loop
        };
        importer.defaultSampleSettings = settings;
        importer.SetOverrideSampleSettings(BuildTargetGroup.Android.ToString(), settings);
    }
}
