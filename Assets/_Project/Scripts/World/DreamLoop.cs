using System;
using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Dialogue;
using Sightless.Player;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The dream loop of an area (GDD 2.7; DEV-14): one per scene that has one. A death with no Tea left wakes the Disciple
    /// at its wake point (the Ash Shrine) and, on the black screen, <see cref="WakeReset"/> resets the whole area in place
    /// (no scene reload, Q1):
    /// <list type="bullet">
    /// <item>every pending enemy attack and the attack turns are dropped (<see cref="CombatDirector.CancelEnemyAttacks"/>);</item>
    /// <item>every <see cref="Room"/> of the <see cref="RoomTracker"/> is reset: every enemy, dead or alive, back where it
    /// started at full health, its AI patrolling again (<see cref="Room.ResetRoom"/>), reflected darts dropped;</item>
    /// <item>an open dialogue is closed;</item>
    /// <item>a new loop starts in <see cref="State"/>: Shrines forgotten but the Ash Shrine; doors and teapots kept;</item>
    /// <item>every listed <see cref="IDreamResettable"/> resets itself.</item>
    /// </list>
    /// The <see cref="PlayerHealth"/> of the scene refers to it (its <c>dreamLoop</c>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DreamLoop : MonoBehaviour, IDreamLoop
    {
        [Tooltip("The Shrines of the area, any order (the menu sorts them by their map order). Exactly one should be the " +
                 "Ash Shrine: the Disciple wakes at its stand point.")]
        [SerializeField] private Shrine[] shrines = Array.Empty<Shrine>();
        [Tooltip("Every room of the area: all are reset on waking.")]
        [SerializeField] private RoomTracker rooms;
        [SerializeField] private CombatDirector combat;
        [Tooltip("Optional: an open dialogue is closed on waking.")]
        [OptionalReference]
        [SerializeField] private DialogueRunner dialogue;
        [Tooltip("Other things that go back to the start of a loop (e.g. the R10 arena door, LD-02). Must implement IDreamResettable.")]
        [SerializeField] private MonoBehaviour[] resettables = Array.Empty<MonoBehaviour>();

        private DreamLoopState _state;
        private readonly List<IDreamResettable> _extra = new List<IDreamResettable>();

        /// <summary>What the loop remembers (made on first use: only the Ash Shrine touched).</summary>
        public DreamLoopState State => _state ??= new DreamLoopState(AshShrine != null ? AshShrine.Id : null);
        /// <summary>The Shrines of the area.</summary>
        public IReadOnlyList<Shrine> Shrines => shrines;

        /// <summary>The Ash Shrine (the first Shrine of that kind), or null.</summary>
        public Shrine AshShrine
        {
            get
            {
                foreach (Shrine s in shrines)
                    if (s != null && s.Kind == ShrineKind.Ash) return s;
                return null;
            }
        }
        /// <summary>The rooms of the area.</summary>
        public RoomTracker Rooms => rooms;

        /// <summary>The area was reset on the black screen (after the state's new loop and the resettables).</summary>
        public event Action AreaReset;

        private void Awake()
        {
            _ = State;
            if (AshShrine == null) Debug.LogError("[DreamLoop] no Ash Shrine: a death with no Tea left goes back to the room's door.", this);
            foreach (MonoBehaviour m in resettables)
                if (m != null && !(m is IDreamResettable))
                    Debug.LogError($"[DreamLoop] {m.name}: listed as resettable but does not implement IDreamResettable.", this);
        }

        /// <summary>Adds something to reset on waking besides the listed ones (tests, objects made at run time).</summary>
        public void AddResettable(IDreamResettable r)
        {
            if (r != null && !_extra.Contains(r)) _extra.Add(r);
        }

        /// <summary>Sets the Shrines (tests, builders). Call before the state is first used.</summary>
        public void SetShrines(Shrine[] value)
        {
            shrines = value ?? Array.Empty<Shrine>();
            _state = null;
        }

        /// <summary>The Shrine with this id, or null.</summary>
        public Shrine FindShrine(string id)
        {
            foreach (Shrine s in shrines)
                if (s != null && s.Id == id) return s;
            return null;
        }

        /// <inheritdoc />
        public bool TryGetWakePoint(out Vector2 feet)
        {
            Shrine ash = AshShrine;
            feet = ash != null ? ash.StandPoint : Vector2.zero;
            return ash != null && isActiveAndEnabled;
        }

        /// <inheritdoc />
        public void WakeReset()
        {
            combat?.CancelEnemyAttacks();
            int enemies = 0;
            if (rooms != null)
                foreach (Room room in rooms.Rooms)
                {
                    if (room == null) continue;
                    room.ResetRoom(combat);
                    enemies += room.Enemies.Count;
                }
            if (dialogue != null) dialogue.StopAll();
            State.Wake();
            foreach (MonoBehaviour m in resettables)
                if (m is IDreamResettable r) r.OnDreamReset();
            foreach (IDreamResettable r in _extra) r.OnDreamReset();
            Debug.Log($"[DreamLoop] woke ({State.WakeCount}): {rooms?.Rooms.Count ?? 0} rooms, {enemies} enemies reset.", this);
            AreaReset?.Invoke();
        }
    }
}
