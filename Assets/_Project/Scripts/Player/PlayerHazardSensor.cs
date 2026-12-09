using System;
using System.Collections.Generic;
using Sightless.World;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Every physics step, checks the Disciple's body box against the zones of its room (DEV-08 spec E; GDD 2.6, 2.8):
    /// updates the <see cref="RoomTracker"/>, marks a <see cref="SafeGround"/> touched, sets
    /// <see cref="PlayerMotor.NearHazard"/> inside a <see cref="HazardAssistZone"/> and raises <see cref="HazardTouched"/>
    /// for every step the body is in a pit or spikes (the receiver decides whether it hurts). Rectangle tests
    /// (<see cref="ZoneOverlap"/>), not trigger callbacks: the player is a Kinematic body.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerHazardSensor : MonoBehaviour
    {
        [SerializeField] private RoomTracker tracker;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private BoxCollider2D body;

        private readonly List<Rect> _zones = new List<Rect>();

        /// <summary>The body is in a pit or spikes: (kind, feet position). Raised every physics step while it is.</summary>
        public event Action<HazardKind, Vector2> HazardTouched;

        /// <summary>The body box in world space.</summary>
        public Rect BodyRect => body != null
            ? ZoneOverlap.Body(transform.position, body.offset, body.size)
            : ZoneOverlap.Body(transform.position, new Vector2(0f, 0.8f), new Vector2(0.6f, 1.6f));

        private void FixedUpdate() => Sense();

        /// <summary>One check (also called by tests).</summary>
        public void Sense()
        {
            if (tracker == null) return;
            Vector2 feet = transform.position;
            Room room = tracker.UpdateRoom(feet);
            bool nearHazard = false;
            if (room != null)
            {
                Rect bodyRect = BodyRect;

                _zones.Clear();
                foreach (SafeGround s in room.SafeGrounds) _zones.Add(s.TouchBounds);
                int safe = ZoneOverlap.FirstOverlap(bodyRect, _zones);
                if (safe >= 0) tracker.NoteTouched(safe);

                _zones.Clear();
                foreach (HazardAssistZone z in room.AssistZones) _zones.Add(z.Bounds);
                nearHazard = ZoneOverlap.FirstOverlap(bodyRect, _zones) >= 0;

                _zones.Clear();
                foreach (HazardZone h in room.Hazards) _zones.Add(h.Bounds);
                int hazard = ZoneOverlap.FirstOverlap(bodyRect, _zones);
                if (hazard >= 0) HazardTouched?.Invoke(room.Hazards[hazard].Kind, feet);
            }
            if (motor != null && motor.isActiveAndEnabled) motor.NearHazard = nearHazard;
        }
    }
}
