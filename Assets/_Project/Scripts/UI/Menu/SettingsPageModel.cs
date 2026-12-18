using System;
using System.Collections.Generic;
using Sightless.Settings;

namespace Sightless.UI.Menu
{
    /// <summary>The rows of the Settings page, top to bottom.</summary>
    public enum SettingsRow
    {
        /// <summary>Master volume.</summary>
        Master,
        /// <summary>Music volume.</summary>
        Music,
        /// <summary>Ambience volume.</summary>
        Ambience,
        /// <summary>Text sounds volume.</summary>
        TextSounds,
        /// <summary>Combat volume.</summary>
        Combat,
        /// <summary>Screen shake 0 / 50 / 100 %.</summary>
        Shake,
        /// <summary>Text speed.</summary>
        TextSpeed,
        /// <summary>Swap left/right channels.</summary>
        Swap,
        /// <summary>Opens the calibration.</summary>
        Calibrate,
        /// <summary>Back.</summary>
        Back,
    }

    /// <summary>What a confirm on a Settings row asks the page to do.</summary>
    public enum SettingsAction
    {
        /// <summary>Nothing more (a toggle already flipped).</summary>
        None,
        /// <summary>Open the calibration.</summary>
        OpenCalibration,
        /// <summary>Leave the page.</summary>
        Back,
    }

    /// <summary>
    /// The Settings page without any drawing (DEV-11): which row the cursor is on, what A/D do on it, what E does, and the text
    /// of every row. Values are read from and written to <see cref="GameSettings"/>, so every change is saved and applied at
    /// once.
    /// </summary>
    public sealed class SettingsPageModel
    {
        private const int BAR_CELLS = 10;
        private static readonly SettingsRow[] Rows = (SettingsRow[])Enum.GetValues(typeof(SettingsRow));
        private readonly GameSettings _settings;

        /// <summary>Creates the model over <paramref name="settings"/>.</summary>
        public SettingsPageModel(GameSettings settings) => _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        /// <summary>Row the cursor is on (index).</summary>
        public int Selected { get; private set; }

        /// <summary>Number of rows.</summary>
        public int Count => Rows.Length;

        /// <summary>The row at <paramref name="index"/>.</summary>
        public SettingsRow RowAt(int index) => Rows[index];

        /// <summary>The row the cursor is on.</summary>
        public SettingsRow SelectedRow => Rows[Selected];

        /// <summary>Moves the cursor (−1 up, +1 down), wrapping.</summary>
        public void Move(int direction) => Selected = ((Selected + Math.Sign(direction)) % Rows.Length + Rows.Length) % Rows.Length;

        /// <summary>A / D (← / →) on the selected row: a bar, the shake and the text speed step; the swap flips; others nothing.</summary>
        public void Change(int direction)
        {
            int dir = Math.Sign(direction);
            if (dir == 0) return;
            SettingsRow row = SelectedRow;
            if (IsVolume(row, out VolumeGroup group))
                _settings.SetVolume(group, _settings.Volume(group) + dir * SettingsData.VOLUME_STEP);
            else if (row == SettingsRow.Shake)
                _settings.SetShake(SettingsData.StepShake(_settings.ShakePercent, dir));
            else if (row == SettingsRow.TextSpeed)
                _settings.SetTextSpeed(SettingsData.StepTextSpeed(_settings.TextSpeed, dir));
            else if (row == SettingsRow.Swap)
                _settings.SetSwapChannels(!_settings.SwapChannels);
        }

        /// <summary>E / Enter / Space on the selected row.</summary>
        public SettingsAction Confirm()
        {
            switch (SelectedRow)
            {
                case SettingsRow.Swap:
                    _settings.SetSwapChannels(!_settings.SwapChannels);
                    return SettingsAction.None;
                case SettingsRow.Calibrate: return SettingsAction.OpenCalibration;
                case SettingsRow.Back: return SettingsAction.Back;
                default: return SettingsAction.None;
            }
        }

        /// <summary>Left column text of a row.</summary>
        public string Label(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.Master: return "Master volume";
                case SettingsRow.Music: return "Music volume";
                case SettingsRow.Ambience: return "Ambience volume";
                case SettingsRow.TextSounds: return "Text sounds volume";
                case SettingsRow.Combat: return "Combat volume";
                case SettingsRow.Shake: return "Screen shake";
                case SettingsRow.TextSpeed: return "Text speed";
                case SettingsRow.Swap: return "Swap left/right channels";
                case SettingsRow.Calibrate: return "Calibrate";
                default: return "Back";
            }
        }

        /// <summary>Right column text of a row (null for a row with no value).</summary>
        public string Value(SettingsRow row)
        {
            if (IsVolume(row, out VolumeGroup group)) return Bar(_settings.Volume(group));
            switch (row)
            {
                case SettingsRow.Shake: return _settings.ShakePercent + "%";
                case SettingsRow.TextSpeed: return _settings.TextSpeed.ToString();
                case SettingsRow.Swap: return _settings.SwapChannels ? "On" : "Off";
                case SettingsRow.Calibrate: return "Delay " + _settings.AudioOffsetMs + " ms";
                default: return null;
            }
        }

        /// <summary>The lines to draw, the cursor marked.</summary>
        public List<MenuLine> Lines()
        {
            var lines = new List<MenuLine>(Rows.Length);
            for (int i = 0; i < Rows.Length; i++)
                lines.Add(new MenuLine(Label(Rows[i]), Value(Rows[i]), i == Selected));
            return lines;
        }

        /// <summary>A bar of ten cells and the percent: <c>[#####-----] 50%</c>.</summary>
        public static string Bar(int percent)
        {
            int filled = Math.Max(0, Math.Min(BAR_CELLS, percent / SettingsData.VOLUME_STEP));
            return "[" + new string('#', filled) + new string('-', BAR_CELLS - filled) + "] " + percent + "%";
        }

        private static bool IsVolume(SettingsRow row, out VolumeGroup group)
        {
            switch (row)
            {
                case SettingsRow.Master: group = VolumeGroup.Master; return true;
                case SettingsRow.Music: group = VolumeGroup.Music; return true;
                case SettingsRow.Ambience: group = VolumeGroup.Ambience; return true;
                case SettingsRow.TextSounds: group = VolumeGroup.TextSounds; return true;
                case SettingsRow.Combat: group = VolumeGroup.Combat; return true;
                default: group = VolumeGroup.Master; return false;
            }
        }
    }
}
