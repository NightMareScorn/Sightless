using NUnit.Framework;
using Sightless.Settings;

namespace Sightless.Tests.Settings
{
    public sealed class SettingsTests
    {
        [TestCase(100, 0f)]
        [TestCase(50, -6.0206f)]
        [TestCase(10, -20f)]
        [TestCase(0, -80f)]
        public void PercentToDb_IsTwentyLogTen_AndZeroIsSilent(int percent, float expected) =>
            Assert.AreEqual(expected, VolumeMath.PercentToDb(percent), 0.001f);

        [Test]
        public void PercentToDb_ClampsAboveHundredAndBelowZero()
        {
            Assert.AreEqual(0f, VolumeMath.PercentToDb(250), 1e-6f);
            Assert.AreEqual(VolumeMath.SILENT_DB, VolumeMath.PercentToDb(-5));
        }

        [Test]
        public void MixerParameters_NameOneParameterPerGroup()
        {
            Assert.AreEqual("MasterVol", MixerParameters.Of(VolumeGroup.Master));
            Assert.AreEqual("TextSoundsVol", MixerParameters.Of(VolumeGroup.TextSounds));
        }

        [Test]
        public void Defaults_AreFullVolume_FullShake_NormalText_NotSwapped_Uncalibrated()
        {
            var d = new SettingsData();
            foreach (VolumeGroup g in System.Enum.GetValues(typeof(VolumeGroup))) Assert.AreEqual(100, d.Volume(g));
            Assert.AreEqual(100, d.ShakePercent);
            Assert.AreEqual(TextSpeed.Normal, d.TextSpeed);
            Assert.AreEqual(40f, d.CharactersPerSecond());
            Assert.IsFalse(d.SwapChannels);
            Assert.AreEqual(0, d.AudioOffsetMs);
            Assert.IsFalse(d.Calibrated);
        }

        [Test]
        public void TextSpeeds_AreTwentyFiveFortySeventy()
        {
            Assert.AreEqual(25f, SettingsData.CharactersPerSecond(TextSpeed.Slow));
            Assert.AreEqual(40f, SettingsData.CharactersPerSecond(TextSpeed.Normal));
            Assert.AreEqual(70f, SettingsData.CharactersPerSecond(TextSpeed.Fast));
        }

        [Test]
        public void Volume_SnapsToTensAndClamps()
        {
            var d = new SettingsData();
            d.SetVolume(VolumeGroup.Music, 64);
            Assert.AreEqual(60, d.Volume(VolumeGroup.Music));
            d.SetVolume(VolumeGroup.Music, 999);
            Assert.AreEqual(100, d.Volume(VolumeGroup.Music));
            d.SetVolume(VolumeGroup.Music, -30);
            Assert.AreEqual(0, d.Volume(VolumeGroup.Music));
        }

        [Test]
        public void Shake_StepsThroughZeroFiftyHundred_AndStopsAtTheEnds()
        {
            Assert.AreEqual(50, SettingsData.StepShake(100, -1));
            Assert.AreEqual(0, SettingsData.StepShake(50, -1));
            Assert.AreEqual(0, SettingsData.StepShake(0, -1));
            Assert.AreEqual(100, SettingsData.StepShake(100, 1));
            Assert.AreEqual(100, SettingsData.StepShake(50, 1));
            var d = new SettingsData { ShakePercent = 70 };
            Assert.AreEqual(50, d.ShakePercent);
        }

        [Test]
        public void TextSpeed_StepsAndStopsAtTheEnds()
        {
            Assert.AreEqual(TextSpeed.Fast, SettingsData.StepTextSpeed(TextSpeed.Normal, 1));
            Assert.AreEqual(TextSpeed.Fast, SettingsData.StepTextSpeed(TextSpeed.Fast, 1));
            Assert.AreEqual(TextSpeed.Slow, SettingsData.StepTextSpeed(TextSpeed.Normal, -1));
        }

        [Test]
        public void AudioOffset_IsClampedToMinus50Plus250()
        {
            var d = new SettingsData { AudioOffsetMs = 900 };
            Assert.AreEqual(250, d.AudioOffsetMs);
            d.AudioOffsetMs = -400;
            Assert.AreEqual(-50, d.AudioOffsetMs);
            d.AudioOffsetMs = 80;
            Assert.AreEqual(0.08, d.AudioOffsetSeconds, 1e-9);
        }

        [Test]
        public void Load_OfAnEmptyStore_GivesDefaults()
        {
            SettingsData d = SettingsStore.Load(new MemorySettingsStorage());
            Assert.AreEqual(100, d.Volume(VolumeGroup.Master));
            Assert.AreEqual(TextSpeed.Normal, d.TextSpeed);
            Assert.IsFalse(d.Calibrated);
        }

        [Test]
        public void SaveThenLoad_RoundTripsEveryValue()
        {
            var storage = new MemorySettingsStorage();
            var d = new SettingsData();
            d.SetVolume(VolumeGroup.Master, 70);
            d.SetVolume(VolumeGroup.Music, 0);
            d.SetVolume(VolumeGroup.Ambience, 30);
            d.SetVolume(VolumeGroup.TextSounds, 50);
            d.SetVolume(VolumeGroup.Combat, 90);
            d.ShakePercent = 50;
            d.TextSpeed = TextSpeed.Fast;
            d.SwapChannels = true;
            d.AudioOffsetMs = 120;
            d.Calibrated = true;
            SettingsStore.Save(storage, d);

            SettingsData l = SettingsStore.Load(storage);
            Assert.AreEqual(70, l.Volume(VolumeGroup.Master));
            Assert.AreEqual(0, l.Volume(VolumeGroup.Music));
            Assert.AreEqual(30, l.Volume(VolumeGroup.Ambience));
            Assert.AreEqual(50, l.Volume(VolumeGroup.TextSounds));
            Assert.AreEqual(90, l.Volume(VolumeGroup.Combat));
            Assert.AreEqual(50, l.ShakePercent);
            Assert.AreEqual(TextSpeed.Fast, l.TextSpeed);
            Assert.IsTrue(l.SwapChannels);
            Assert.AreEqual(120, l.AudioOffsetMs);
            Assert.IsTrue(l.Calibrated);
        }

        [Test]
        public void Load_ofAnUnknownTextSpeed_FallsBackToNormal()
        {
            var storage = new MemorySettingsStorage();
            storage.SetInt("sightless.textSpeed", 9);
            Assert.AreEqual(TextSpeed.Normal, SettingsStore.Load(storage).TextSpeed);
        }

        [Test]
        public void GameSettings_SavesAtOnce_AndRaisesChanged()
        {
            var storage = new MemorySettingsStorage();
            var settings = new GameSettings(storage);
            int raised = 0;
            settings.Changed += () => raised++;
            settings.SetVolume(VolumeGroup.Combat, 40);
            settings.SetSwapChannels(true);
            settings.SetAudioOffset(75);
            Assert.AreEqual(3, raised);
            var again = new GameSettings(storage);
            Assert.AreEqual(40, again.Volume(VolumeGroup.Combat));
            Assert.IsTrue(again.SwapChannels);
            Assert.AreEqual(75, again.AudioOffsetMs);
            Assert.IsTrue(again.Calibrated, "storing an offset marks the calibration done");
        }

        [Test]
        public void GameSettings_MarkCalibrated_KeepsTheOffsetAtZero()
        {
            var settings = new GameSettings(new MemorySettingsStorage());
            settings.MarkCalibrated();
            Assert.IsTrue(settings.Calibrated);
            Assert.AreEqual(0, settings.AudioOffsetMs);
        }

        [Test]
        public void PanSwap_InvertsTheSign_OnlyWhenSwapped()
        {
            Assert.AreEqual(-0.6f, PanSwap.Apply(0.6f, true));
            Assert.AreEqual(0.6f, PanSwap.Apply(0.6f, false));
            Assert.AreEqual(1f, PanSwap.Apply(-1f, true));
            Assert.AreEqual(0f, PanSwap.Apply(0f, true) + 0f);
        }

        [TestCase(3, 100, 3)]
        [TestCase(3, 50, 1)]
        [TestCase(-3, 50, -1)]
        [TestCase(1, 50, 0)]
        [TestCase(4, 0, 0)]
        [TestCase(-4, 0, 0)]
        [TestCase(0, 100, 0)]
        public void ShakeScale_RoundsTheMagnitudeDown_KeepsTheDirection(int pixels, int percent, int expected) =>
            Assert.AreEqual(expected, ShakeScale.Pixels(pixels, percent));
    }
}
