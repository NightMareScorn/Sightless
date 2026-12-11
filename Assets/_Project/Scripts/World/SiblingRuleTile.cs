using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.World
{
    /// <summary>
    /// A Rule Tile that treats every tile of its <see cref="siblingGroup"/> as itself (ART-06). A neighbour rule
    /// <c>This</c> matches the tile itself or a sibling, <c>NotThis</c> matches anything else, so the courtyard's ash-topped
    /// solid and clean solid join into one block with no edge where they meet. An empty group behaves as a plain
    /// <see cref="RuleTile"/>.
    /// </summary>
    public class SiblingRuleTile : RuleTile
    {
        [Tooltip("Tiles with the same non-empty group join as one block.")]
        public string siblingGroup = string.Empty;

        /// <summary>True when <paramref name="other"/> is this tile or a tile of the same non-empty group.</summary>
        public bool IsSibling(TileBase other)
        {
            if (other is RuleOverrideTile overrideTile) other = overrideTile.m_InstanceTile;
            if (other == this) return true;
            return !string.IsNullOrEmpty(siblingGroup) && other is SiblingRuleTile sibling
                   && sibling.siblingGroup == siblingGroup;
        }

        /// <inheritdoc />
        public override bool RuleMatch(int neighbor, TileBase other)
        {
            switch (neighbor)
            {
                case TilingRuleOutput.Neighbor.This: return IsSibling(other);
                case TilingRuleOutput.Neighbor.NotThis: return !IsSibling(other);
                default: return base.RuleMatch(neighbor, other);
            }
        }
    }
}
