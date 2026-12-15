using System;
using Sightless.Audio;
using Sightless.Core;
using Sightless.Dialogue;
using Sightless.Input;
using Sightless.Player;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The Disciple and the Shrines (GDD 5.3; DEV-14). Every physics step its body box is tested against the Shrines' zones
    /// of the <see cref="DreamLoop"/> (rectangles, like <see cref="PlayerHazardSensor"/>): passing one touches it for the
    /// loop (bell, lit). Standing in a zone shows the E while E may act (<see cref="ShrineRules.MayInteract"/>); E then
    /// refills health and Tea at a rest Shrine and raises <see cref="Interacted"/> (the teleport menu opens on it).
    /// </summary>
    [DefaultExecutionOrder(-40)] // after the hazard sensor (-50)
    [DisallowMultipleComponent]
    public sealed class ShrineInteractor : MonoBehaviour
    {
        [SerializeField] private DreamLoop loop;
        [SerializeField] private PlayerHealth health;
        [Tooltip("The player's sensor: its body box.")]
        [SerializeField] private PlayerHazardSensor sensor;
        [SerializeField] private InputReader input;
        [Tooltip("Optional: E belongs to a dialogue while it captures it.")]
        [OptionalReference]
        [SerializeField] private DialogueRunner dialogue;
        [OptionalReference]
        [SerializeField] private WorldSoundsConfig sounds;
        [OptionalReference]
        [SerializeField] private AudioCueScheduler scheduler;

        /// <summary>The Shrine whose zone the body is in, or null.</summary>
        public Shrine Current { get; private set; }

        /// <summary>A Shrine was touched for the first time in this loop.</summary>
        public event Action<Shrine> Touched;
        /// <summary>E acted at a Shrine (after the refill of a rest Shrine): open the menu on it.</summary>
        public event Action<Shrine> Interacted;

        /// <summary>True when E would act now.</summary>
        public bool MayInteract => health != null && ShrineRules.MayInteract(Current != null,
            dialogue != null && dialogue.CapturesInteract, health.IsPlaying, health.ControlsLocked);

        private void OnEnable()
        {
            if (input != null) input.InteractPressed += OnInteract;
            if (loop != null) loop.State.Woke += RefreshLit;
            RefreshLit();
        }

        private void OnDisable()
        {
            if (input != null) input.InteractPressed -= OnInteract;
            if (loop != null) loop.State.Woke -= RefreshLit;
        }

        private void FixedUpdate()
        {
            if (sensor != null) Sense(sensor.BodyRect);
        }

        private void LateUpdate()
        {
            if (loop == null) return;
            bool show = MayInteract;
            foreach (Shrine s in loop.Shrines)
                if (s != null) s.ShowPrompt(show && s == Current);
        }

        /// <summary>One check of the body box <paramref name="body"/> (FixedUpdate; tests call it directly).</summary>
        public void Sense(Rect body)
        {
            Current = null;
            if (loop == null) return;
            foreach (Shrine s in loop.Shrines)
            {
                if (s == null || !ZoneOverlap.Overlaps(body, s.Zone)) continue;
                Current = s;
                break;
            }
            if (Current == null || !ShrineRules.MayTouch(true, health == null || health.IsPlaying)) return;
            if (!loop.State.TouchShrine(Current.Id)) return;
            Current.SetLit(true);
            if (scheduler != null && sounds != null)
                scheduler.PlayNow(sounds.ShrineTouchClip, new CueMix(0f, sounds.ShrineTouchVolumeDb));
            Debug.Log($"[Shrine] {Current.DisplayName} touched.", this);
            Touched?.Invoke(Current);
        }

        private void OnInteract() => PressInteract();

        /// <summary>E pressed. Returns true when it acted at a Shrine (refill at a rest Shrine, then <see cref="Interacted"/>).</summary>
        public bool PressInteract()
        {
            if (!MayInteract) return false;
            Shrine s = Current;
            if (ShrineRules.Refills(s.Kind))
            {
                health.RefillAll();
                if (scheduler != null && sounds != null)
                    scheduler.PlayNow(sounds.ShrineRefillClip, new CueMix(0f, sounds.ShrineRefillVolumeDb));
                Debug.Log($"[Shrine] {s.DisplayName}: full health and Tea.", this);
            }
            Interacted?.Invoke(s);
            return true;
        }

        /// <summary>Draws every Shrine lit when touched in this loop.</summary>
        public void RefreshLit()
        {
            if (loop == null) return;
            foreach (Shrine s in loop.Shrines)
                if (s != null) s.SetLit(loop.State.IsShrineTouched(s.Id));
        }
    }
}
