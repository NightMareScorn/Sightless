using Sightless.Player;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// ART-14: the slash picture of a Strike. One sprite covers the Strike's reach box (<see cref="StrikeConfig.Reach"/> x
    /// <see cref="StrikeConfig.ReachHeight"/>, 1.5 x 2 u at 48 x 64 px and 32 PPU): its left-centre pivot sits on the player's x
    /// and the centre height of the box, turned to the way the move was thrown. Shown for every swing, also one that hits
    /// nothing: frame 0 during Active, then frames 1 and 2 for two game frames each. A move cancelled in Startup never reaches
    /// Active, so it shows nothing. Listens to <see cref="PlayerStrike.Swung"/>; changes no gameplay.
    /// Lives on the Player prefab with a child SpriteRenderer (see StrikeSlashSetup in the editor tools).
    /// </summary>
    public sealed class StrikeSlashVisual : MonoBehaviour
    {
        [Tooltip("The picture. A child of the player, drawn above the Disciple. Hidden when no slash shows.")]
        [SerializeField] private SpriteRenderer slash;

        [Tooltip("Strike. Empty: on this object or a parent, else the first in the scene.")]
        [Core.OptionalReference]
        [SerializeField] private PlayerStrike strike;

        [Tooltip("Motor, for the facing. Empty: on this object or a parent.")]
        [Core.OptionalReference]
        [SerializeField] private PlayerMotor motor;

        [Header("Sheets (3 frames each)")]
        [SerializeField] private Sprite[] strike1 = new Sprite[0];
        [SerializeField] private Sprite[] strike2 = new Sprite[0];
        [SerializeField] private Sprite[] strike3 = new Sprite[0];
        [SerializeField] private Sprite[] counter = new Sprite[0];

        /// <summary>Source picture size in units (48 x 64 px at 32 PPU): the sprite is scaled from this to the reach box.</summary>
        private static readonly Vector2 SourceSize = new Vector2(1.5f, 2f);

        private bool _showing;
        private double _activeTime;
        private double _activeSeconds;
        private double _tailFrameSeconds;
        private Sprite[] _sheet;
        private int _facing = 1;
        private bool _subscribed;

        private void Start() => Subscribe();

        private void OnEnable()
        {
            if (strike != null || _subscribed) Subscribe();
        }

        private void OnDisable()
        {
            if (strike != null && _subscribed) strike.Swung -= OnSwung;
            _subscribed = false;
            Hide();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            if (strike == null) strike = GetComponentInParent<PlayerStrike>();
            if (strike == null) strike = FindFirstObjectByType<PlayerStrike>();
            if (motor == null) motor = GetComponentInParent<PlayerMotor>();
            if (strike == null) return;
            strike.Swung += OnSwung;
            _subscribed = true;
            Hide();
        }

        private void OnSwung(StrikeInfo info, int targetsHit)
        {
            StrikeConfig config = strike.Config;
            if (config == null || slash == null) return;
            StrikeFrameData data = config.ToFrameData();
            _activeTime = info.ActiveTime;
            _activeSeconds = data.Seconds(info.Move.ActiveFrames);
            _tailFrameSeconds = data.Seconds(StrikeSlashTiming.TAIL_GAME_FRAMES);
            _sheet = SheetFor(StrikeSlashTiming.SheetIndex(info.Kind, info.ComboIndex));
            _facing = motor != null && motor.FacingDirection < 0 ? -1 : 1;
            _showing = true;
        }

        private Sprite[] SheetFor(int index)
        {
            switch (index)
            {
                case 1: return strike2;
                case 2: return strike3;
                case 3: return counter;
                default: return strike1;
            }
        }

        private void LateUpdate()
        {
            if (!_showing || slash == null || strike == null) return;
            int frame = StrikeSlashTiming.Frame(strike.ClockNow, _activeTime, _activeSeconds, _tailFrameSeconds);
            if (frame < 0 || _sheet == null || frame >= _sheet.Length)
            {
                if (frame < 0 && strike.ClockNow < _activeTime) return; // the Active time is a hair ahead of the first LateUpdate
                Hide();
                return;
            }

            StrikeConfig config = strike.Config;
            Vector3 feet = strike.transform.position;
            slash.transform.position = new Vector3(feet.x, feet.y + config.ReachHeight * 0.5f, slash.transform.position.z);
            slash.transform.localScale = new Vector3(_facing * config.Reach / SourceSize.x, config.ReachHeight / SourceSize.y, 1f);
            slash.sprite = _sheet[frame];
            slash.enabled = true;
        }

        private void Hide()
        {
            _showing = false;
            if (slash != null) slash.enabled = false;
        }
    }
}
