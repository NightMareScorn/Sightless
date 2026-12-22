using UnityEngine;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using Sightless.Combat;
using Sightless.Core.Timing;
using Sightless.Enemies;
using Sightless.Player;
using UnityEngine.InputSystem;
#endif

namespace Sightless.World
{
    /// <summary>Area1 playtest commands and their F10 overlay in the Editor and Development builds.</summary>
    [DisallowMultipleComponent]
    public sealed class Area1PlaytestMenu : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private PlayerHealth health;
        [SerializeField] private CombatDirector combat;
        [SerializeField] private ShrineTeleporter teleporter;
        [SerializeField] private Room gatekeeperEntrance;
        [SerializeField] private GatekeeperEncounter encounter;
        [SerializeField] private Gatekeeper boss;

        private Func<bool> _invulnerable;
        private bool _visible;

        /// <summary>Whether this menu is protecting the player from damage.</summary>
        public bool GodMode { get; private set; }

        private bool CanAct => isActiveAndEnabled && !GamePause.IsPaused && health != null
                               && health.Model != null && health.IsPlaying;
        private bool CanTeleport => CanAct && !health.ControlsLocked && teleporter != null
                                    && !teleporter.IsTeleporting && gatekeeperEntrance != null && encounter != null
                                    && encounter.Timeline.Stage == EncounterStage.Idle;
        private bool CanSetBossHealth => CanAct && encounter != null && encounter.Timeline.Stage == EncounterStage.Fighting
                                         && boss != null && boss.IsAlive;
        private bool CanResetDream => CanAct && (teleporter == null || !teleporter.IsTeleporting);

        private void OnEnable()
        {
            _invulnerable ??= () => GodMode;
            combat?.AddInvulnerability(_invulnerable);
        }

        private void OnDisable()
        {
            GodMode = false;
            _visible = false;
            combat?.RemoveInvulnerability(_invulnerable);
        }

        /// <summary>Toggles a damage protection source on the existing combat director.</summary>
        public void ToggleGodMode()
        {
            if (CanAct && combat != null) GodMode = !GodMode;
        }

        /// <summary>Fills health and Tea the same way a Shrine does.</summary>
        public void RefillHealthAndTea()
        {
            if (CanAct) health.RefillAll();
        }

        /// <summary>Starts the standard teleport to the room entrance. The boss door still uses E.</summary>
        public bool TeleportToGatekeeper() => CanTeleport && teleporter.Begin(gatekeeperEntrance.EntryPoint);

        /// <summary>Sets the living boss to 40 percent of maximum health during combat.</summary>
        public bool SetBossHealthToPhaseTwo() =>
            CanSetBossHealth && boss.SetHealthForPlaytest(Mathf.Max(1, Mathf.RoundToInt(boss.Health.Max * 0.4f)));

        /// <summary>Leaves the boss alive at one HP for a finishing Strike.</summary>
        public bool SetBossHealthToOne() => CanSetBossHealth && boss.SetHealthForPlaytest(1);

        /// <summary>Makes the next boss combo end with a Heavy.</summary>
        public bool QueueBossHeavy() => CanSetBossHealth && boss.QueueHeavyForPlaytest();

        /// <summary>Starts an ordinary no-Tea death, which wakes the player at the Ash Shrine.</summary>
        public bool TriggerDreamReset()
        {
            if (!CanResetDream) return false;
            GodMode = false;
            health.SetTeaCharges(0);
            health.TakeDamage(health.Model.Current, health.Now);
            return true;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f10Key.wasPressedThisFrame) _visible = !_visible;
            if (!_visible) return;

            if (keyboard.digit1Key.wasPressedThisFrame) ToggleGodMode();
            else if (keyboard.digit2Key.wasPressedThisFrame) RefillHealthAndTea();
            else if (keyboard.digit3Key.wasPressedThisFrame) TeleportToGatekeeper();
            else if (keyboard.digit4Key.wasPressedThisFrame) SetBossHealthToPhaseTwo();
            else if (keyboard.digit5Key.wasPressedThisFrame) SetBossHealthToOne();
            else if (keyboard.digit6Key.wasPressedThisFrame) TriggerDreamReset();
            else if (keyboard.digit7Key.wasPressedThisFrame) QueueBossHeavy();
        }

        private void OnGUI()
        {
            if (!_visible) return;
            float top = Mathf.Round(Screen.height * (36f / 360f)) + 8f;
            GUI.Box(new Rect(8f, top, 245f, 192f), "Debug Menu (F10)");
            GUILayout.BeginArea(new Rect(16f, top + 25f, 229f, 163f));
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && CanAct && combat != null;
            if (GUILayout.Button(GodMode ? "1  God Mode: On" : "1  God Mode: Off")) ToggleGodMode();
            GUI.enabled = enabled && CanAct;
            if (GUILayout.Button("2  Refill Health & Tea")) RefillHealthAndTea();
            GUI.enabled = enabled && CanTeleport;
            if (GUILayout.Button("3  Teleport to The Gatekeeper")) TeleportToGatekeeper();
            GUI.enabled = enabled && CanSetBossHealth;
            if (GUILayout.Button("4  Set Boss HP to 40%")) SetBossHealthToPhaseTwo();
            if (GUILayout.Button("5  Set Boss HP to 1")) SetBossHealthToOne();
            GUI.enabled = enabled && CanResetDream;
            if (GUILayout.Button("6  Trigger Dream Reset")) TriggerDreamReset();
            GUI.enabled = enabled && CanSetBossHealth;
            if (GUILayout.Button(boss != null && boss.HeavyQueued ? "7  Next Combo: Heavy (queued)" : "7  Next Combo: Heavy")) QueueBossHeavy();
            GUI.enabled = enabled;
            GUILayout.EndArea();
        }
#endif
    }
}
