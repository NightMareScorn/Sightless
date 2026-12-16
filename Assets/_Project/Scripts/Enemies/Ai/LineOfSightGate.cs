using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Keeps a Dart Thrower from throwing through walls (LD-02, plan Q3): its range is a straight-line distance, so without
    /// this it would attack from the next room, or through a floor. Lets an attack start only with a free line from the
    /// enemy's body centre to the player's. A one-way platform does not block, as for <see cref="Physics2DEnemyTerrain"/>.
    /// An attack already started is not stopped. Put it beside the <see cref="RhythmEnemy"/>; not together with
    /// <see cref="EnemyAi"/>, which is the gate of an enemy that walks.
    /// </summary>
    [RequireComponent(typeof(RhythmEnemy))]
    [DisallowMultipleComponent]
    public sealed class LineOfSightGate : MonoBehaviour, IEnemyAttackGate
    {
        [Tooltip("Layers that can block the line. Triggers, moving bodies and enemy bodies never do.")]
        [SerializeField] private LayerMask blockers = ~0;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[16];
        private RhythmEnemy _enemy;

        /// <inheritdoc />
        public bool MayStartAttack
        {
            get
            {
                if (_enemy == null) _enemy = GetComponent<RhythmEnemy>();
                Vector2 from = _enemy.Position + new Vector2(0f, _enemy.BodyHeight * 0.5f);
                return IsClear(from, _enemy.PlayerCenter);
            }
        }

        /// <summary>True when nothing solid lies between two points.</summary>
        public bool IsClear(Vector2 from, Vector2 to)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(blockers);
            int count = Physics2D.Linecast(from, to, filter, _hits);
            for (int i = 0; i < count; i++)
            {
                Collider2D c = _hits[i].collider;
                if (c == null || Physics2DEnemyTerrain.Ignored(c) || Physics2DEnemyTerrain.IsOneWay(c)) continue;
                return false;
            }
            return true;
        }
    }
}
