using CastleWars.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleWars.Client.Tests
{
    /// <summary>M14: every clip is in the build, imported mono Vorbis, small, and the settings are saved on the phone.</summary>
    public class SoundEditModeTests
    {
        private static readonly string[] Clips = { "ui_click", "build", "build_complete", "collect", "march", "battle", "demolish", "error", "city_ambience", "music_calm" };

        [Test]
        public void EveryClipLoadsAndIsImportedAsMonoVorbis()
        {
            long bytes = 0;
            foreach (var name in Clips)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + name);
                Assert.IsNotNull(clip, name);
                Assert.AreEqual(1, clip.channels, name);
                var path = AssetDatabase.GetAssetPath(clip);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Assert.IsTrue(importer.forceToMono, name);
                Assert.AreEqual(AudioCompressionFormat.Vorbis, importer.defaultSampleSettings.compressionFormat, name);
                bytes += new System.IO.FileInfo(path).Length;
            }
            Assert.Less(bytes, 1_000_000, "the sound should stay well under a megabyte");
            Assert.Greater(Resources.Load<AudioClip>("Audio/music_calm").length, 60f, "the music loop runs over a minute");
        }

        [Test]
        public void VolumesAreClampedAndSaved()
        {
            float m = GameAudio.MusicVolume, s = GameAudio.SfxVolume; bool mo = GameAudio.MusicOn, so = GameAudio.SfxOn;
            try
            {
                GameAudio.Set(1.7f, -0.2f, false, true);
                Assert.AreEqual(1f, GameAudio.MusicVolume);
                Assert.AreEqual(0f, GameAudio.SfxVolume);
                Assert.AreEqual(1f, PlayerPrefs.GetFloat(GameAudio.MusicKey));
                Assert.AreEqual(0, PlayerPrefs.GetInt(GameAudio.MusicOnKey));
                int before = GameAudio.Played;
                GameAudio.Play(Sfx.Click); // no audio object in edit mode: counted, silent, no error
                Assert.AreEqual(before + 1, GameAudio.Played);
            }
            finally { GameAudio.Set(m, s, mo, so); }
        }
    }
}
