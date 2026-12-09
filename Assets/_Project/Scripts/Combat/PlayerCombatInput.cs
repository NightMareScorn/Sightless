using Sightless.Input;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Combat
{
    /// <summary>
    /// Glue between the timestamped <see cref="InputReader"/> (DEV-04) and the <see cref="CombatResolver"/>:
    /// forwards Parry / Dodge / Strike presses with their dsp timestamps and the side the player faces.
    /// This is the only combat class that references InputReader. It only judges; the Dodge roll and
    /// Strike animation themselves belong to the player state machine (later task).
    /// </summary>
    public sealed class PlayerCombatInput : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private CombatDirector combat;
        [Tooltip("Facing source. If empty, Fallback Facing is used.")]
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private CombatSide fallbackFacing = CombatSide.Right;

        /// <summary>The side the player currently faces.</summary>
        public CombatSide Facing => motor != null ? CombatSides.FromSign(motor.FacingDirection) : fallbackFacing;

        private void OnEnable()
        {
            if (input == null)
            {
                Debug.LogError("[PlayerCombatInput] no InputReader assigned.", this);
                return;
            }
            input.ParryPressed += OnParry;
            input.DodgePressed += OnDodge;
            input.StrikePressed += OnStrike;
        }

        private void OnDisable()
        {
            if (input == null) return;
            input.ParryPressed -= OnParry;
            input.DodgePressed -= OnDodge;
            input.StrikePressed -= OnStrike;
        }

        private void OnParry(double time) => Submit(CombatResponse.Parry, time);
        private void OnDodge(double time)
        {
            if (!CountsAsAnswer(CombatResponse.Dodge, motor == null || motor.CanStartDodge))
            {
                Debug.Log("[PlayerCombatInput] Dodge pressed while it cannot start (cooldown or mid-dodge): not counted.", this);
                return;
            }
            Submit(CombatResponse.Dodge, time);
        }
        private void OnStrike(double time) => Submit(CombatResponse.Strike, time);

        /// <summary>
        /// GDD 2.2 (DEV-07 S2): a Dodge that cannot start (cooldown, or a roll / air-dash already running) is not
        /// sent to the resolver at all: no judgement, no sound, no early-press lockout, no anti-mash. An attack
        /// coming then lands as a Hit unless another valid press answers it. Parry and Strike always count.
        /// </summary>
        public static bool CountsAsAnswer(CombatResponse response, bool dodgeCanStart) =>
            response != CombatResponse.Dodge || dodgeCanStart;

        private void Submit(CombatResponse response, double time)
        {
            if (combat == null || combat.Resolver == null) return;
            combat.Resolver.Submit(response, Facing, time);
        }
    }
}
