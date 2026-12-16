using Sightless.Core;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// A wooden door someone else opens and closes (LD-02: the two arena doors, the courtyard gate): solid while closed, no
    /// collider while open, when it shows its open sprite, or nothing when it has none (an empty way through). Stands on this object's position (bottom centre). Unlike
    /// <see cref="ShortcutDoor"/> it has no rule of its own.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    [DisallowMultipleComponent]
    public sealed class LockDoor : MonoBehaviour
    {
        [Tooltip("Door size, u: centred on x, standing on this object's y.")]
        [SerializeField] private Vector2 size = new Vector2(1f, 3f);
        [Tooltip("Closed when the scene starts.")]
        [SerializeField] private bool closed;
        [OptionalReference]
        [SerializeField] private SpriteRenderer body;
        [OptionalReference]
        [SerializeField] private Sprite closedSprite;
        [Tooltip("Empty: nothing is drawn while open.")]
        [OptionalReference]
        [SerializeField] private Sprite openSprite;

        /// <summary>True while it blocks the way.</summary>
        public bool IsClosed => closed;

        /// <summary>Closes or opens it at once. Returns true when that changed anything.</summary>
        public bool SetClosed(bool value)
        {
            bool changed = closed != value;
            closed = value;
            Apply();
            return changed;
        }

        private void Awake() => Apply();

        private void Apply()
        {
            var box = GetComponent<BoxCollider2D>();
            box.size = size;
            box.offset = new Vector2(0f, size.y * 0.5f);
            box.enabled = closed;
            if (body == null) return;
            Sprite s = closed ? closedSprite : openSprite;
            body.enabled = closed || openSprite != null;
            if (s != null) body.sprite = s;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 0.4f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0f, size.y * 0.5f, 0f), size);
        }
    }
}
