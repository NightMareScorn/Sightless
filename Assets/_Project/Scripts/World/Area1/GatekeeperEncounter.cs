using System;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Core.Timing;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Input;
using Sightless.Player;
using Sightless.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sightless.World
{
    /// <summary>
    /// The door of The Gatekeeper and the fight around it (DEV-15; GDD 5.7). Standing at the door shows the small E; E darkens the
    /// screen (0.3 s), moves the Disciple into the arena at <see cref="playerFeet"/> facing right, puts the boss at its start and
    /// closes the door behind (a <see cref="LockDoor"/> that stays shut until the boss dies), lightens (0.3 s), and 1.0 s later
    /// the boss starts and the health bar shows. When the boss dies: 1.5 s, a 1.0 s fade to black, then the next scene (the
    /// ending, DEV-17) at once; with an empty <see cref="nextScene"/>, a text and R for the area again from the Ash Shrine. The dream wake (<see cref="IDreamResettable"/>) puts everything back: boss at full
    /// health at its start, door open, bar hidden, fight not started. Order of things: <see cref="GatekeeperEncounterTimeline"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GatekeeperEncounter : MonoBehaviour, IDreamResettable
    {
        [Header("Player")]
        [SerializeField] private PlayerHealth health;
        [Tooltip("The player's sensor: its body box.")]
        [SerializeField] private PlayerHazardSensor sensor;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private InputReader input;
        [SerializeField] private CombatDirector combat;
        [OptionalReference]
        [SerializeField] private RoomTracker rooms;
        [OptionalReference]
        [SerializeField] private GameCamera gameCamera;
        [OptionalReference]
        [Tooltip("E belongs to a dialogue while it captures it.")]
        [SerializeField] private DialogueRunner dialogue;

        [Header("Door, boss, bar")]
        [SerializeField] private ScreenFader fader;
        [SerializeField] private Gatekeeper boss;
        [Tooltip("The door behind the Disciple: closed when the fight starts, open again on the dream wake.")]
        [SerializeField] private LockDoor arenaDoor;
        [OptionalReference]
        [SerializeField] private BossHealthBarView bar;
        [Tooltip("The small E.")]
        [SerializeField] private SpriteRenderer prompt;
        [Tooltip("The text over the black screen (a canvas above the screen fade).")]
        [SerializeField] private Text message;

        [Header("Boss audio")]
        [SerializeField] private AudioClip roarClip;
        [SerializeField] private AudioClip deathClip;

        [Header("Places")]
        [Tooltip("Zone where E works, u: a box this wide and tall standing on this object's position.")]
        [SerializeField] private Vector2 zoneSize = new Vector2(2f, 3f);
        [Tooltip("Feet of the Disciple when the fight begins (inside the arena, x ≈ 406).")]
        [SerializeField] private Vector2 playerFeet = new Vector2(406f, -4f);
        [Tooltip("Where the boss stands at the start of the fight (x ≈ 417).")]
        [SerializeField] private Vector2 bossFeet = new Vector2(417f, -4f);

        [Header("After the boss")]
        [Tooltip("Scene loaded when the death fade is black (it is in the build settings). Empty: the text below, and R plays this scene again.")]
        [SerializeField] private string nextScene = string.Empty;
        [SerializeField, TextArea] private string text = "The Gatekeeper has fallen.\nR: play again from Ash Shrine";

        private readonly GatekeeperEncounterTimeline _timeline = new GatekeeperEncounterTimeline();
        private Func<bool> _lock;
        private Func<float> _darkness;
        private bool _barHidden;

        /// <summary>The order of things.</summary>
        public GatekeeperEncounterTimeline Timeline => _timeline;
        /// <summary>The zone in world space.</summary>
        public Rect Zone
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - zoneSize.x * 0.5f, p.y, zoneSize.x, zoneSize.y);
            }
        }
        /// <summary>True when E would act now.</summary>
        public bool MayEnter => _timeline.Stage == EncounterStage.Idle && health != null && sensor != null
            && ShrineRules.MayInteract(ZoneOverlap.Overlaps(sensor.BodyRect, Zone), dialogue != null && dialogue.CapturesInteract,
                health.IsPlaying, health.ControlsLocked);
        /// <summary>True when the screen is black and R works (no next scene).</summary>
        public bool IsWaitingForRestart => _timeline.Stage == EncounterStage.Over && string.IsNullOrEmpty(nextScene);
        /// <summary>The scene after the boss (empty: the text and R).</summary>
        public string NextScene => nextScene;
        /// <summary>Loads a scene (tests replace it).</summary>
        public Action<string> LoadScene { get; set; } = SceneManager.LoadScene;

        private void OnEnable()
        {
            _lock ??= () => _timeline.LocksControls;
            _darkness ??= () => _timeline.Darkness(GamePause.UnscaledNow);
            if (input != null) input.InteractPressed += OnInteract;
            if (health != null) health.AddControlLock(_lock);
            if (fader != null) fader.AddSource(_darkness);
            if (boss != null) boss.Died += OnBossDied;
            if (message != null) message.enabled = false;
        }

        private void OnDisable()
        {
            if (input != null) input.InteractPressed -= OnInteract;
            if (health != null) health.RemoveControlLock(_lock);
            if (fader != null) fader.RemoveSource(_darkness);
            if (boss != null) boss.Died -= OnBossDied;
        }

        private void OnInteract() => Enter(GamePause.UnscaledNow);

        /// <summary>E pressed at <paramref name="now"/>. Returns true when it acted.</summary>
        public bool Enter(double now) => !GamePause.IsPaused && MayEnter && _timeline.Enter(now);

        private void OnBossDied(RhythmEnemy who)
        {
            if (_timeline.BossDied(GamePause.UnscaledNow)) PlayBossCue(deathClip);
        }

        private void PlayBossCue(AudioClip clip)
        {
            if (clip == null || boss == null || combat == null || combat.Scheduler == null || combat.Player == null) return;
            CombatAudioConfig config = combat.AudioConfig;
            Vector2 offset = boss.Position - (Vector2)combat.Player.position;
            CueMix mix = CombatFeedbackAudio.EnemyMix(config != null ? config.Spatial : SpatialAudioSettings.GddDefault,
                config != null && config.SwapStereo, offset, 0f);
            combat.Scheduler.PlayNow(clip, mix, CueRoute.Effects);
        }

        private void Update()
        {
            if (GamePause.IsPaused) return;
            Step(GamePause.UnscaledNow);
            Keyboard kb = Keyboard.current;
            if (!IsWaitingForRestart || kb == null || !kb.rKey.wasPressedThisFrame) return;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>One frame at <paramref name="now"/> (Update; tests call it directly).</summary>
        public void Step(double now)
        {
            if (prompt != null) prompt.enabled = MayEnter;
            switch (_timeline.Tick(now))
            {
                case EncounterEvent.Cut:
                    Cut();
                    break;
                case EncounterEvent.SettlingStarted:
                    PlayBossCue(roarClip);
                    break;
                case EncounterEvent.FightStart:
                    if (boss != null && boss.IsAlive) boss.BeginFight();
                    if (bar != null) bar.Show();
                    _barHidden = false;
                    break;
                case EncounterEvent.Over:
                    if (!string.IsNullOrEmpty(nextScene)) LoadScene(nextScene);
                    else if (message != null)
                    {
                        message.text = text;
                        message.enabled = true;
                    }
                    break;
            }
            if (_timeline.Stage >= EncounterStage.DeathFade && !_barHidden)
            {
                _barHidden = true;
                if (bar != null) bar.Hide();
            }
        }

        /// <summary>The screen is black: the Disciple into the arena, the boss at its start, the door shut behind.</summary>
        private void Cut()
        {
            combat?.CancelEnemyAttacks();
            if (motor != null)
            {
                motor.Teleport(playerFeet);
                motor.Face(1);
            }
            if (boss != null) boss.transform.position = new Vector3(bossFeet.x, bossFeet.y, boss.transform.position.z);
            if (arenaDoor != null) arenaDoor.SetClosed(true);
            rooms?.UpdateRoom(playerFeet);
            if (gameCamera != null) gameCamera.CutToPlayer();
            Debug.Log($"[GatekeeperEncounter] the Disciple at ({playerFeet.x:0.#}, {playerFeet.y:0.#}), the door is shut.", this);
        }

        /// <inheritdoc />
        public void OnDreamReset()
        {
            _timeline.Reset();
            _barHidden = false;
            if (arenaDoor != null) arenaDoor.SetClosed(false);
            if (bar != null) bar.ResetBar();
            if (message != null) message.enabled = false;
            if (boss != null) boss.ResetFight(new Vector3(bossFeet.x, bossFeet.y, boss.transform.position.z));
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.3f, 0.2f, 0.9f);
            Rect r = Zone;
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
            Gizmos.DrawWireSphere(playerFeet, 0.3f);
            Gizmos.DrawWireSphere(bossFeet, 0.3f);
        }
    }
}
