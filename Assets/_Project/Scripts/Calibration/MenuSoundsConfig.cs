using UnityEngine;

namespace Sightless.Calibration
{
    /// <summary>
    /// The placeholder sounds of the menus and the calibration (DEV-11; real ones in AUD-xx): the cursor move, the confirm, the
    /// bell of the left/right test and the two metronome ticks. Asset: <c>Assets/_Project/Resources/SightlessMenuSounds.asset</c>
    /// (a Resources folder, so a menu made at run time finds it without a scene reference).
    /// </summary>
    public sealed class MenuSoundsConfig : ScriptableObject
    {
        /// <summary>Resources path (no extension).</summary>
        public const string RESOURCE_PATH = "SightlessMenuSounds";

        [SerializeField] private AudioClip uiMove;
        [SerializeField] private AudioClip uiConfirm;
        [SerializeField] private AudioClip calibBell;
        [SerializeField] private AudioClip calibTick;
        [SerializeField] private AudioClip calibCountIn;

        /// <summary>Cursor move.</summary>
        public AudioClip UiMove => uiMove;
        /// <summary>Confirm (also the feedback after a bell answer).</summary>
        public AudioClip UiConfirm => uiConfirm;
        /// <summary>Bell of the left/right test.</summary>
        public AudioClip CalibBell => calibBell;
        /// <summary>Measured metronome tick.</summary>
        public AudioClip CalibTick => calibTick;
        /// <summary>Count-in tick (another pitch).</summary>
        public AudioClip CalibCountIn => calibCountIn;

        /// <summary>Fills the config (Editor tool, tests).</summary>
        public void Set(AudioClip move, AudioClip confirm, AudioClip bell, AudioClip tick, AudioClip countIn)
        {
            uiMove = move;
            uiConfirm = confirm;
            calibBell = bell;
            calibTick = tick;
            calibCountIn = countIn;
        }

        /// <summary>The asset, or null when it is missing.</summary>
        public static MenuSoundsConfig Load() => Resources.Load<MenuSoundsConfig>(RESOURCE_PATH);
    }
}
