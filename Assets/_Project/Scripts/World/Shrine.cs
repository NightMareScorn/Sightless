using Sightless.Core;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// A Shrine (GDD 5.3; DEV-14): passing it touches it for the rest of the loop (a bell, it lights up), standing in its
    /// zone shows a small E, and E opens the teleport menu (a rest Shrine refills first). Rules in <see cref="ShrineRules"/>,
    /// sensing and E in <see cref="ShrineInteractor"/>, memory in <see cref="DreamLoopState"/>. Not a respawn point: only the
    /// Ash Shrine is where the Disciple wakes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Shrine : MonoBehaviour
    {
        [Tooltip("Stable id, unique in the scene (the loop remembers Shrines by it).")]
        [SerializeField] private string id = "shrine";
        [Tooltip("Name in the teleport menu.")]
        [SerializeField] private string displayName = "Shrine";
        [Tooltip("Order on the map, left to right: the menu lists Shrines by it.")]
        [SerializeField] private int order;
        [SerializeField] private ShrineKind kind = ShrineKind.Waypoint;
        [Tooltip("Feet position the Disciple is put at when teleported here (and woken, for the Ash Shrine). Empty = this object.")]
        [OptionalReference]
        [SerializeField] private Transform standPoint;
        [Tooltip("Touch zone, u: a box this wide and tall standing on this object's position. GDD: 2 × 3.")]
        [SerializeField] private Vector2 zoneSize = new Vector2(2f, 3f);

        [Header("Placeholder look")]
        [OptionalReference]
        [SerializeField] private SpriteRenderer body;
        [OptionalReference]
        [SerializeField] private Sprite unlitSprite;
        [OptionalReference]
        [SerializeField] private Sprite litSprite;
        [Tooltip("The small E shown while the Disciple may press it here.")]
        [OptionalReference]
        [SerializeField] private SpriteRenderer prompt;

        /// <summary>Stable id.</summary>
        public string Id => id;
        /// <summary>Name in the menu.</summary>
        public string DisplayName => displayName;
        /// <summary>Order on the map (left to right).</summary>
        public int Order => order;
        /// <summary>Kind.</summary>
        public ShrineKind Kind => kind;
        /// <summary>Feet position to teleport to.</summary>
        public Vector2 StandPoint => standPoint != null ? (Vector2)standPoint.position : (Vector2)transform.position;
        /// <summary>The touch zone in world space.</summary>
        public Rect Zone
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - zoneSize.x * 0.5f, p.y, zoneSize.x, zoneSize.y);
            }
        }
        /// <summary>True while drawn lit.</summary>
        public bool IsLit { get; private set; }
        /// <summary>True while the E is shown.</summary>
        public bool PromptShown => prompt != null && prompt.enabled;

        /// <summary>Sets the data (tests, builders).</summary>
        public void Configure(string shrineId, string name, int mapOrder, ShrineKind shrineKind)
        {
            id = shrineId;
            displayName = name;
            order = mapOrder;
            kind = shrineKind;
        }

        /// <summary>Draws it lit (touched in this loop) or not.</summary>
        public void SetLit(bool lit)
        {
            IsLit = lit;
            if (body == null) return;
            Sprite s = lit ? litSprite : unlitSprite;
            if (s != null) body.sprite = s;
        }

        /// <summary>Shows or hides the E.</summary>
        public void ShowPrompt(bool show)
        {
            if (prompt != null && prompt.enabled != show) prompt.enabled = show;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = kind == ShrineKind.Rest ? new Color(0.4f, 0.9f, 0.5f, 0.9f) : new Color(0.9f, 0.75f, 0.3f, 0.9f);
            Rect r = Zone;
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
            Vector2 s = StandPoint;
            Gizmos.DrawLine(s + Vector2.left * 0.3f, s + Vector2.right * 0.3f);
        }
    }
}
