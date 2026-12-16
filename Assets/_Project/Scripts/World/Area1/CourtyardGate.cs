using Sightless.Audio;
using Sightless.Core;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The wooden gate from the Ash Shrine to the courtyard (LD-02 spec C): closed until the Master has spoken, then open for
    /// good. The loop remembers it among the opened doors (<see cref="DreamLoopState.OpenDoor"/>), so waking from a dream
    /// finds it open.
    /// </summary>
    [RequireComponent(typeof(LockDoor))]
    [DisallowMultipleComponent]
    public sealed class CourtyardGate : MonoBehaviour
    {
        [Tooltip("Stable id, unique among the doors of the scene.")]
        [SerializeField] private string id = "ash_gate";
        [SerializeField] private DreamLoop loop;
        [OptionalReference]
        [SerializeField] private WorldSoundsConfig sounds;
        [OptionalReference]
        [SerializeField] private AudioCueScheduler scheduler;

        private LockDoor _door;

        private LockDoor Door => _door != null ? _door : _door = GetComponent<LockDoor>();
        /// <summary>Stable id.</summary>
        public string Id => id;
        /// <summary>True once open.</summary>
        public bool IsOpen => !Door.IsClosed;

        private void Start()
        {
            if (loop != null && loop.State.IsDoorOpen(id)) Door.SetClosed(false);
        }

        /// <summary>Opens it for good, with the shortcut door's sound. Nothing when already open.</summary>
        public void Open()
        {
            if (loop != null) loop.State.OpenDoor(id);
            if (!Door.SetClosed(false)) return;
            if (scheduler != null && sounds != null && sounds.DoorOpenClip != null)
                scheduler.PlayNow(sounds.DoorOpenClip, new CueMix(0f, sounds.DoorOpenVolumeDb));
            Debug.Log($"[CourtyardGate] {id}: opened for good.", this);
        }
    }
}
