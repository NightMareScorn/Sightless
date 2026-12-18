using System;
using UnityEngine;

namespace Sightless.Settings
{
    /// <summary>Where settings are kept: PlayerPrefs in the game, memory in tests.</summary>
    public interface ISettingsStorage
    {
        /// <summary>True when <paramref name="key"/> was saved.</summary>
        bool Has(string key);
        /// <summary>Reads an int.</summary>
        int GetInt(string key, int fallback);
        /// <summary>Writes an int.</summary>
        void SetInt(string key, int value);
        /// <summary>Flushes to disk.</summary>
        void Save();
    }

    /// <summary><see cref="ISettingsStorage"/> on PlayerPrefs.</summary>
    public sealed class PlayerPrefsStorage : ISettingsStorage
    {
        /// <inheritdoc />
        public bool Has(string key) => PlayerPrefs.HasKey(key);
        /// <inheritdoc />
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        /// <inheritdoc />
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        /// <inheritdoc />
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary><see cref="ISettingsStorage"/> in memory (tests, the Editor outside Play mode).</summary>
    public sealed class MemorySettingsStorage : ISettingsStorage
    {
        private readonly System.Collections.Generic.Dictionary<string, int> _values =
            new System.Collections.Generic.Dictionary<string, int>();

        /// <inheritdoc />
        public bool Has(string key) => _values.ContainsKey(key);
        /// <inheritdoc />
        public int GetInt(string key, int fallback) => _values.TryGetValue(key, out int v) ? v : fallback;
        /// <inheritdoc />
        public void SetInt(string key, int value) => _values[key] = value;
        /// <inheritdoc />
        public void Save() { }
    }

    /// <summary>Reads and writes <see cref="SettingsData"/> in an <see cref="ISettingsStorage"/> (PlayerPrefs keys <c>sightless.*</c>).</summary>
    public static class SettingsStore
    {
        private const string PREFIX = "sightless.";
        private const string SHAKE = PREFIX + "shake";
        private const string TEXT_SPEED = PREFIX + "textSpeed";
        private const string SWAP = PREFIX + "swapChannels";
        private const string OFFSET = PREFIX + "audioOffsetMs";
        private const string CALIBRATED = PREFIX + "calibrated";

        private static string VolumeKey(VolumeGroup g) => PREFIX + "volume." + g;

        /// <summary>Loads settings; any key never saved keeps its default.</summary>
        public static SettingsData Load(ISettingsStorage storage)
        {
            var d = new SettingsData();
            foreach (VolumeGroup g in Enum.GetValues(typeof(VolumeGroup)))
                d.SetVolume(g, storage.GetInt(VolumeKey(g), d.Volume(g)));
            d.ShakePercent = storage.GetInt(SHAKE, d.ShakePercent);
            int speed = storage.GetInt(TEXT_SPEED, (int)d.TextSpeed);
            d.TextSpeed = Enum.IsDefined(typeof(TextSpeed), speed) ? (TextSpeed)speed : TextSpeed.Normal;
            d.SwapChannels = storage.GetInt(SWAP, 0) != 0;
            d.AudioOffsetMs = storage.GetInt(OFFSET, 0);
            d.Calibrated = storage.GetInt(CALIBRATED, 0) != 0;
            return d;
        }

        /// <summary>Writes every value and flushes.</summary>
        public static void Save(ISettingsStorage storage, SettingsData d)
        {
            foreach (VolumeGroup g in Enum.GetValues(typeof(VolumeGroup)))
                storage.SetInt(VolumeKey(g), d.Volume(g));
            storage.SetInt(SHAKE, d.ShakePercent);
            storage.SetInt(TEXT_SPEED, (int)d.TextSpeed);
            storage.SetInt(SWAP, d.SwapChannels ? 1 : 0);
            storage.SetInt(OFFSET, d.AudioOffsetMs);
            storage.SetInt(CALIBRATED, d.Calibrated ? 1 : 0);
            storage.Save();
        }
    }
}
