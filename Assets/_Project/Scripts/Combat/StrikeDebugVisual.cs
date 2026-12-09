using Sightless.Player;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Sandbox-only (DEV-07 S1): a box over the Strike's reach in front of the player, so the phases can be seen
    /// without animation. Bright during Active (one colour for the combo and air Strike, another for the Counter),
    /// dim during Startup and Recovery, hidden when idle. A Dodge that cancels Recovery makes the dim box vanish at
    /// once (checklist A7/A8). Not the real visual.
    /// </summary>
    public sealed class StrikeDebugVisual : MonoBehaviour
    {
        [SerializeField] private PlayerStrike strike;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private StrikeConfig config;
        [Tooltip("The box (a white sprite scaled to the reach); tinted per phase.")]
        [SerializeField] private SpriteRenderer box;

        [SerializeField] private Color activeColor = new Color(1f, 0.85f, 0.2f, 0.8f);
        [SerializeField] private Color counterActiveColor = new Color(0.2f, 0.9f, 1f, 0.85f);
        [SerializeField] private Color windColor = new Color(1f, 1f, 1f, 0.15f);

        /// <summary>Colour of the box for a phase, or null when hidden (idle).</summary>
        public static Color? ColorFor(StrikePhase phase, StrikeKind kind, Color active, Color counterActive, Color wind)
        {
            switch (phase)
            {
                case StrikePhase.Active:
                    return kind == StrikeKind.Counter ? counterActive : active;
                case StrikePhase.Startup:
                case StrikePhase.Recovery:
                    return wind;
                default:
                    return null;
            }
        }

        /// <summary>Centre and size of the reach box of <see cref="StrikeReach"/> for a player at <paramref name="feet"/>.</summary>
        public static void BoxFor(Vector2 feet, int facing, float reach, float height, out Vector2 center, out Vector2 size)
        {
            float dir = facing < 0 ? -1f : 1f;
            center = feet + new Vector2(dir * reach * 0.5f, height * 0.5f);
            size = new Vector2(reach, height);
        }

        private void LateUpdate()
        {
            if (box == null || strike == null || strike.Model == null || config == null) return;
            StrikeComboModel m = strike.Model;
            Color? c = ColorFor(m.Phase, m.Current.Kind, activeColor, counterActiveColor, windColor);
            box.enabled = c.HasValue;
            if (!c.HasValue) return;

            int facing = motor != null ? motor.FacingDirection : 1;
            BoxFor(strike.transform.position, facing, config.Reach, config.ReachHeight, out Vector2 center, out Vector2 size);
            box.transform.position = new Vector3(center.x, center.y, 0f);
            box.transform.localScale = new Vector3(size.x, size.y, 1f);
            box.color = c.Value;
        }
    }
}
