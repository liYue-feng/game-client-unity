using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class ReplacedAudioCatalogTests
    {
        private static readonly Dictionary<string, float> PlaceholderSeconds = new Dictionary<string, float>
        {
            ["hit"] = 0.08f,
            ["slash"] = 0.30f,
            ["parry"] = 0.12f,
            ["heavy_hit"] = 0.18f,
            ["punch"] = 0.06f,
            ["damage_taken"] = 0.15f,
            ["death"] = 0.30f,
            ["boss_death"] = 0.50f,
            ["dash"] = 0.15f,
            ["footstep"] = 0.04f,
            ["ui_click"] = 0.04f,
            ["ui_confirm"] = 0.08f,
            ["ui_cancel"] = 0.08f,
            ["ui_coin"] = 0.08f,
            ["levelup"] = 0.30f,
            ["exp_pickup"] = 0.08f,
            ["special_skill"] = 0.40f,
            ["buff_activate"] = 0.25f,
            ["ambient_wind"] = 2f,
            ["ambient_rain"] = 2f,
            ["bgm_menu"] = 3f,
            ["bgm_battle"] = 3f,
            ["bgm_boss"] = 3f,
            ["game_over"] = 0.50f,
            ["victory"] = 0.50f,
        };

        [Test]
        public void EveryCatalogKey_LoadsNonPlaceholderClip()
        {
            Assert.That(SoundCatalog.Catalog.Count, Is.EqualTo(PlaceholderSeconds.Count));
            var host = new GameObject("[ReplacedAudio]");
            try
            {
                var audio = host.AddComponent<AudioManager>();
                audio.Initialize();
                foreach (var pair in SoundCatalog.Catalog)
                {
                    var resourceName = Path.GetFileNameWithoutExtension(pair.Value.suggestedFile);
                    var clip = DeferredGameAssets.Load<AudioClip>("Sounds/" + resourceName);
                    Assert.That(clip, Is.Not.Null, pair.Key);
                    Assert.That(audio.IsLoadedFromResources(pair.Key), Is.True, pair.Key);
                    Assert.That(clip.length, Is.GreaterThan(PlaceholderSeconds[pair.Key]), pair.Key);
                    if (pair.Key.StartsWith("bgm_", StringComparison.Ordinal))
                    {
                        Assert.That(clip.length, Is.GreaterThanOrEqualTo(60f), pair.Key);
                        Assert.That(ReadMidpointRms(pair.Value.suggestedFile), Is.GreaterThan(0.01f), pair.Key);
                    }
                    else if (pair.Key.StartsWith("ambient_", StringComparison.Ordinal))
                    {
                        Assert.That(clip.length, Is.GreaterThanOrEqualTo(4f), pair.Key);
                    }

                    AssertImport(pair.Key, pair.Value.suggestedFile);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BgmCue_FirstBossSwitchesAndLastBossReturns()
        {
            var cues = new BgmCueState();
            Assert.That(cues.EnterMenu(), Is.EqualTo(BgmCueState.Menu));
            Assert.That(cues.ActiveBosses, Is.EqualTo(0));
            Assert.That(cues.EnterBattle(), Is.EqualTo(BgmCueState.Battle));
            Assert.That(cues.NotifyBossSpawned(), Is.EqualTo(BgmCueState.Boss));
            Assert.That(cues.NotifyBossSpawned(), Is.EqualTo(BgmCueState.Boss));
            Assert.That(cues.ActiveBosses, Is.EqualTo(2));
            Assert.That(cues.NotifyBossRemoved(), Is.EqualTo(BgmCueState.Boss));
            Assert.That(cues.ActiveBosses, Is.EqualTo(1));
            Assert.That(cues.NotifyBossRemoved(), Is.EqualTo(BgmCueState.Battle));
            Assert.That(cues.ActiveBosses, Is.EqualTo(0));
        }

        [Test]
        public void AudioManager_CrossfadesBossAndRestoresBattle()
        {
            var host = new GameObject("[ReplacedAudioFade]");
            try
            {
                var audio = host.AddComponent<AudioManager>();
                audio.Initialize();
                audio.PlayBGM(BgmCueState.Menu, 0f);
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Menu));
                Assert.That(audio.IsBgmCrossfading, Is.False);
                Assert.That(audio.Cues.ActiveBosses, Is.EqualTo(0));

                audio.PlayBGM(BgmCueState.Boss, 1f);
                Assert.That(audio.IsBgmCrossfading, Is.True);
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Boss));
                audio.TickBgmFade(0.5f);
                Assert.That(audio.IsBgmCrossfading, Is.True);
                audio.TickBgmFade(0.5f);
                Assert.That(audio.IsBgmCrossfading, Is.False);
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Boss));

                audio.NotifyBossSpawned();
                audio.NotifyBossSpawned();
                Assert.That(audio.Cues.ActiveBosses, Is.EqualTo(2));
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Boss));
                audio.NotifyBossRemoved(true);
                Assert.That(audio.Cues.ActiveBosses, Is.EqualTo(1));
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Boss));
                audio.NotifyBossRemoved(false);
                Assert.That(audio.Cues.ActiveBosses, Is.EqualTo(0));
                Assert.That(audio.Cues.CurrentCue, Is.EqualTo(BgmCueState.Battle));
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Boss));
                audio.NotifyBossSpawned();
                audio.NotifyBossRemoved(true);
                Assert.That(audio.Cues.ActiveBosses, Is.EqualTo(0));
                Assert.That(audio.RequestedBgmKey, Is.EqualTo(BgmCueState.Battle));
                Assert.That(audio.IsBgmCrossfading, Is.True);
                Assert.That(audio.Cues.CurrentCue, Is.EqualTo(BgmCueState.Battle));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SavedVolumes_ApplyWhenAudioManagerInitializesAgain()
        {
            var saved = CaptureVolumes();
            var first = new GameObject("[ReplacedAudioPrefs1]");
            GameObject second = null;
            try
            {
                PlayerPrefs.SetFloat(AudioManager.MasterVolumePrefKey, 0.25f);
                PlayerPrefs.SetFloat(AudioManager.BgmVolumePrefKey, 0.15f);
                PlayerPrefs.SetFloat(AudioManager.SfxVolumePrefKey, 0.35f);

                var audio = first.AddComponent<AudioManager>();
                audio.Initialize();
                AssertVolumes(audio, 0.25f, 0.15f, 0.35f);
                Object.DestroyImmediate(first);
                first = null;

                second = new GameObject("[ReplacedAudioPrefs2]");
                var restarted = second.AddComponent<AudioManager>();
                restarted.Initialize();
                AssertVolumes(restarted, 0.25f, 0.15f, 0.35f);
            }
            finally
            {
                if (first != null) Object.DestroyImmediate(first);
                if (second != null) Object.DestroyImmediate(second);
                RestoreVolumes(saved);
            }
        }

        [Test]
        public void SettingsUi_BgmSliderWritesSeparatePref()
        {
            ReleaseInstalledAudioManagers();
            var saved = CaptureVolumes();
            var host = new GameObject("[ReplacedAudioSettingsHost]");
            SettingsUI ui = null;
            try
            {
                PlayerPrefs.SetFloat(AudioManager.MasterVolumePrefKey, 0.8f);
                PlayerPrefs.SetFloat(AudioManager.BgmVolumePrefKey, 0.6f);
                PlayerPrefs.SetFloat(AudioManager.SfxVolumePrefKey, 0.8f);
                var audio = host.AddComponent<AudioManager>();
                audio.Initialize();
                ui = SettingsUI.Show();

                Text bgmValue = null;
                Text guide = null;
                var plusButtons = new List<Button>();
                foreach (var text in ui.GetComponentsInChildren<Text>(true))
                {
                    if (text.gameObject.name == "VolVal_音乐") bgmValue = text;
                    if (text.gameObject.name == "Guide") guide = text;
                }

                foreach (var button in ui.GetComponentsInChildren<Button>(true))
                {
                    if (button.gameObject.name == "Btn_+") plusButtons.Add(button);
                }

                Assert.That(bgmValue, Is.Not.Null);
                Assert.That(bgmValue.text, Is.EqualTo("60%"));
                Assert.That(bgmValue.fontSize, Is.GreaterThanOrEqualTo(16));
                Assert.That(bgmValue.font.name, Is.EqualTo("MaShanZheng-Regular"));
                Assert.That(guide, Is.Not.Null);
                foreach (var binding in new[] { "WASD", "攻击：J", "弹反：K", "冲刺：L", "重击：I" })
                    Assert.That(guide.text, Does.Contain(binding));
                Assert.That(plusButtons.Count, Is.EqualTo(3));

                plusButtons[1].onClick.Invoke();
                Assert.That(bgmValue.text, Is.EqualTo("70%"));
                Assert.That(PlayerPrefs.GetFloat(AudioManager.BgmVolumePrefKey), Is.EqualTo(0.7f).Within(0.001f));
                Assert.That(audio.bgmVolume, Is.EqualTo(0.7f).Within(0.001f));
                Assert.That(audio.masterVolume, Is.EqualTo(0.8f).Within(0.001f));
                Assert.That(audio.sfxVolume, Is.EqualTo(0.8f).Within(0.001f));
            }
            finally
            {
                if (ui != null) Object.DestroyImmediate(ui.gameObject);
                Object.DestroyImmediate(host);
                RestoreVolumes(saved);
            }
        }

        [Test]
        public void PlaybackHelpers_DoNothingWhenServiceMissing()
        {
            ReleaseInstalledAudioManagers();
            Assert.DoesNotThrow(() => AudioManager.PlayIfReady(BgmCueState.Menu));
            Assert.DoesNotThrow(() => AudioManager.PlaySfxIfReady("victory"));
            Assert.DoesNotThrow(() => AudioManager.PlaySfxIfReady("ui_coin"));
            Assert.DoesNotThrow(() => AudioManager.SetMasterVolumeIfReady(0.2f));
            Assert.DoesNotThrow(() => AudioManager.SetBgmVolumeIfReady(0.2f));
            Assert.DoesNotThrow(() => AudioManager.SetSfxVolumeIfReady(0.2f));
        }

        [Test]
        public void PartialShutdown_ReleasesSharedSourceWithoutTouchingDestroyedClip()
        {
            var host = new GameObject("[ReplacedAudioPartial]");
            AudioClip resource = null;
            try
            {
                var audio = host.AddComponent<AudioManager>();
                var generated = AudioClip.Create("partial-generated", 32, 1, 8000, false);
                resource = AudioClip.Create("partial-resource", 32, 1, 8000, false);
                var source = host.AddComponent<AudioSource>();
                source.clip = resource;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var audioType = typeof(AudioManager);
                audioType.GetField("_bgmA", flags).SetValue(audio, source);
                audioType.GetField("_bgmActive", flags).SetValue(audio, source);
                var pool = audioType.GetField("_sfxPool", flags).GetValue(audio);
                pool.GetType().GetMethod("Enqueue").Invoke(pool, new object[] { source });
                var clips = (IDictionary)audioType.GetField("_clips", flags).GetValue(audio);
                clips["partial-generated"] = generated;
                clips["partial-resource"] = resource;
                var generatedSet = audioType.GetField("_generatedRuntimeClips", flags).GetValue(audio);
                generatedSet.GetType().GetMethod("Add").Invoke(generatedSet, new object[] { generated });

                Assert.DoesNotThrow(() => audio.Shutdown());
                Assert.That(source == null, Is.True);
                Assert.That(generated == null, Is.True);
                Assert.That(resource == null, Is.False);
                Assert.That(audioType.GetField("_bgmA", flags).GetValue(audio), Is.Null);
                Assert.That(audioType.GetField("_bgmActive", flags).GetValue(audio), Is.Null);
                Assert.That((int)pool.GetType().GetProperty("Count").GetValue(pool), Is.Zero);
            }
            finally
            {
                if (resource != null)
                {
                    Object.DestroyImmediate(resource);
                }

                Object.DestroyImmediate(host);
            }
        }

        private static void ReleaseInstalledAudioManagers()
        {
            var installed = Object.FindObjectsOfType<AudioManager>();
            for (var i = 0; i < installed.Length; i++)
            {
                if (installed[i] != null)
                {
                    Object.DestroyImmediate(installed[i].gameObject);
                }
            }

            typeof(AudioManager)
                .GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
        }

        private static void AssertImport(string key, string fileName)
        {
            var resourceName = Path.GetFileNameWithoutExtension(fileName);
            var isDeferred = DeferredGameAssets.GroupFor("Sounds/" + resourceName) != null;
            var assetPath = "Assets/" + (isDeferred ? "DeferredAssets" : "Resources") + "/Sounds/" + fileName;
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            Assert.That(importer, Is.Not.Null, key);
            Assert.That(importer.forceToMono, Is.True, key);
            var settings = importer.defaultSampleSettings;
            Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis), key);
            var bgm = key.StartsWith("bgm_", StringComparison.Ordinal);
            Assert.That(importer.loadInBackground, Is.EqualTo(bgm), key);
            Assert.That(
                settings.loadType,
                Is.EqualTo(bgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad),
                key);
            Assert.That(settings.preloadAudioData, Is.EqualTo(!bgm), key);
        }

        private static float ReadMidpointRms(string fileName)
        {
            var path = Path.Combine(Application.dataPath, "DeferredAssets", "Sounds", fileName);
            var bytes = File.ReadAllBytes(path);
            var dataLength = BitConverter.ToInt32(bytes, 40);
            var sampleCount = dataLength / 2;
            var start = 44 + (sampleCount / 2) * 2;
            var count = Math.Min(4096, sampleCount / 2);
            double sum = 0d;
            for (var i = 0; i < count; i++)
            {
                var sample = BitConverter.ToInt16(bytes, start + (i * 2)) / 32768d;
                sum += sample * sample;
            }

            return (float)Math.Sqrt(sum / count);
        }

        private static void AssertVolumes(AudioManager audio, float master, float bgm, float sfx)
        {
            Assert.That(audio.masterVolume, Is.EqualTo(master).Within(0.001f));
            Assert.That(audio.bgmVolume, Is.EqualTo(bgm).Within(0.001f));
            Assert.That(audio.sfxVolume, Is.EqualTo(sfx).Within(0.001f));
        }

        private static VolumePrefs CaptureVolumes()
        {
            return new VolumePrefs
            {
                HadMaster = PlayerPrefs.HasKey(AudioManager.MasterVolumePrefKey),
                HadBgm = PlayerPrefs.HasKey(AudioManager.BgmVolumePrefKey),
                HadSfx = PlayerPrefs.HasKey(AudioManager.SfxVolumePrefKey),
                Master = PlayerPrefs.GetFloat(AudioManager.MasterVolumePrefKey, 0.8f),
                Bgm = PlayerPrefs.GetFloat(AudioManager.BgmVolumePrefKey, 0.6f),
                Sfx = PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey, 0.8f),
            };
        }

        private static void RestoreVolumes(VolumePrefs saved)
        {
            RestoreKey(AudioManager.MasterVolumePrefKey, saved.HadMaster, saved.Master);
            RestoreKey(AudioManager.BgmVolumePrefKey, saved.HadBgm, saved.Bgm);
            RestoreKey(AudioManager.SfxVolumePrefKey, saved.HadSfx, saved.Sfx);
        }

        private static void RestoreKey(string key, bool hadKey, float value)
        {
            if (hadKey) PlayerPrefs.SetFloat(key, value);
            else PlayerPrefs.DeleteKey(key);
        }

        private struct VolumePrefs
        {
            public bool HadMaster;
            public bool HadBgm;
            public bool HadSfx;
            public float Master;
            public float Bgm;
            public float Sfx;
        }
    }
}
