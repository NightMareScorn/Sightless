using System;
using Sightless.Audio;
using Sightless.Core;
using Sightless.Player;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The arena of Area 1 (R10; GDD 5.4, LD-02 spec E): locks its doors behind the Disciple and opens them when every enemy
    /// of its <see cref="Room"/> is dead. Rules in <see cref="ArenaLockModel"/>. List it in <see cref="DreamLoop"/>: waking
    /// brings the enemies back and opens the doors again.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaLock : MonoBehaviour, IDreamResettable
    {
        [Tooltip("The arena: its enemies decide when the doors open.")]
        [SerializeField] private Room room;
        [SerializeField] private PlayerMotor player;
        [SerializeField] private LockDoor[] doors = Array.Empty<LockDoor>();
        [Tooltip("The inside of the arena, u. Its bottom is the floor.")]
        [SerializeField] private Rect arena = new Rect(0f, 0f, 20f, 10f);
        [Tooltip("The doors close only with the feet this far from the left and right ends, u.")]
        [SerializeField, Min(0f)] private float edgeMargin = 2f;
        [OptionalReference]
        [SerializeField] private WorldSoundsConfig sounds;
        [OptionalReference]
        [SerializeField] private AudioCueScheduler scheduler;

        private ArenaLockModel _model;

        /// <summary>The rules (made on first use).</summary>
        public ArenaLockModel Model => _model ??= new ArenaLockModel(arena, edgeMargin);
        /// <summary>The inside of the arena (u).</summary>
        public Rect Arena => arena;

        private void FixedUpdate()
        {
            if (player != null) Step(player.transform.position, player.IsGrounded);
        }

        /// <summary>One step with the Disciple's feet (FixedUpdate; tests call it directly).</summary>
        public void Step(Vector2 feet, bool grounded)
        {
            bool allDead = room != null && room.Enemies.Count > 0 && room.Fallen.Count >= room.Enemies.Count;
            if (Model.Step(feet, grounded, allDead)) Apply(playSound: true);
        }

        /// <inheritdoc />
        public void OnDreamReset()
        {
            Model.Reset();
            Apply(playSound: false);
        }

        private void Apply(bool playSound)
        {
            bool changed = false;
            foreach (LockDoor d in doors)
                if (d != null) changed |= d.SetClosed(Model.DoorsClosed);
            if (!changed) return;
            Debug.Log($"[ArenaLock] {name}: {Model.State}.", this);
            if (!playSound || scheduler == null || sounds == null) return;
            AudioClip clip = Model.DoorsClosed ? sounds.DoorLockedClip : sounds.DoorOpenClip;
            float db = Model.DoorsClosed ? sounds.DoorLockedVolumeDb : sounds.DoorOpenVolumeDb;
            if (clip != null) scheduler.PlayNow(clip, new CueMix(0f, db));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.9f, 0.3f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(arena.center, arena.size);
        }
    }
}
