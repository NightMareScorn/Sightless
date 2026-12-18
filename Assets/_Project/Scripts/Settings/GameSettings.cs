using System;
using UnityEngine;

namespace Sightless.Settings
{
    /// <summary>
    /// The settings in use, shared by every scene (DEV-11). <see cref="Shared"/> loads from PlayerPrefs the first time it
    /// is read, so a scene started directly in the Editor (no Bootstrap) already has the saved values. Outside Play mode
    /// it is an in-memory default that never touches PlayerPrefs, so EditMode tests do not read the developer's own
    /// settings. Every change is saved at once and raised on <see cref="Changed"/>, so volume, shake, text speed, pan and
    /// the audio offset apply live.
    /// </summary>
    public sealed class GameSettings
    {
        private static GameSettings _shared;

        // Play mode without a domain reload keeps statics: start each run from a fresh load of PlayerPrefs.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _shared = null;

        private readonly ISettingsStorage _storage;
        private readonly SettingsData _data;

        /// <summary>Creates settings over <paramref name="storage"/> (loads it).</summary>
        public GameSettings(ISettingsStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _data = SettingsStore.Load(storage);
        }

        /// <summary>The settings of the running game.</summary>
        public static GameSettings Shared => _shared ??= new GameSettings(
            Application.isPlaying ? (ISettingsStorage)new PlayerPrefsStorage() : new MemorySettingsStorage());

        /// <summary>Replaces <see cref="Shared"/> (tests); null makes the next read create the default again.</summary>
        public static void SetShared(GameSettings settings) => _shared = settings;

        /// <summary>Raised after any value changed and was saved.</summary>
        public event Action Changed;

        /// <summary>The values. Change them with the setters below so the change is saved and raised.</summary>
        public SettingsData Data => _data;

        /// <summary>Volume bar of <paramref name="group"/>, 0..100.</summary>
        public int Volume(VolumeGroup group) => _data.Volume(group);
        /// <summary>Screen shake percent.</summary>
        public int ShakePercent => _data.ShakePercent;
        /// <summary>Text speed.</summary>
        public TextSpeed TextSpeed => _data.TextSpeed;
        /// <summary>Characters per second of the text speed.</summary>
        public float CharactersPerSecond => _data.CharactersPerSecond();
        /// <summary>True when left and right are swapped.</summary>
        public bool SwapChannels => _data.SwapChannels;
        /// <summary>Audio offset (ms).</summary>
        public int AudioOffsetMs => _data.AudioOffsetMs;
        /// <summary>Audio offset (s).</summary>
        public double AudioOffsetSeconds => _data.AudioOffsetSeconds;
        /// <summary>True once the calibration was done or skipped.</summary>
        public bool Calibrated => _data.Calibrated;

        /// <summary>Sets a volume bar.</summary>
        public void SetVolume(VolumeGroup group, int percent) => Change(() => _data.SetVolume(group, percent));
        /// <summary>Sets the screen shake percent.</summary>
        public void SetShake(int percent) => Change(() => _data.ShakePercent = percent);
        /// <summary>Sets the text speed.</summary>
        public void SetTextSpeed(TextSpeed speed) => Change(() => _data.TextSpeed = speed);
        /// <summary>Swaps or restores the channels.</summary>
        public void SetSwapChannels(bool swapped) => Change(() => _data.SwapChannels = swapped);
        /// <summary>Stores the audio offset (clamped) and marks the calibration done.</summary>
        public void SetAudioOffset(int ms) => Change(() =>
        {
            _data.AudioOffsetMs = ms;
            _data.Calibrated = true;
        });
        /// <summary>Marks the calibration done (also when skipped).</summary>
        public void MarkCalibrated() => Change(() => _data.Calibrated = true);

        private void Change(Action apply)
        {
            apply();
            SettingsStore.Save(_storage, _data);
            Changed?.Invoke();
        }
    }
}
