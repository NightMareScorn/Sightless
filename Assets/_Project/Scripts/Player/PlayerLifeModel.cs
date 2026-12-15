using System;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>Where the Disciple is in the death / hazard cycle.</summary>
    public enum LifeState
    {
        /// <summary>Playing (possibly drinking, possibly invulnerable).</summary>
        Alive,
        /// <summary>The death time (GDD 2.7): controls locked, no hits, then a respawn.</summary>
        Dying,
        /// <summary>After a pit or spikes (GDD 2.6): frozen and hidden, no hits, then the move to SafeGround.</summary>
        HazardReturn,
    }

    /// <summary>What one <see cref="PlayerLifeModel.Tick"/> finished.</summary>
    public enum LifeEvent
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>The death time is over: apply <see cref="PlayerLifeModel.PendingRespawn"/> now.</summary>
        Respawned,
        /// <summary>The hazard return time is over: move to <see cref="PlayerLifeModel.PendingSafePoint"/> now.</summary>
        ReturnedToSafeGround,
        /// <summary>
        /// A <see cref="RespawnKind.DreamWake"/> reached the black screen (DEV-14): reset the area, move to the Ash Shrine
        /// and refill now. The death phase goes on (screen fading in); <see cref="Respawned"/> comes at its end.
        /// </summary>
        DreamReset,
    }

    /// <summary>Durations of <see cref="PlayerLifeModel"/> (GDD 2.6, 2.7; DEV-08, decided 09/12/2026).</summary>
    [Serializable]
    public struct LifeTimings
    {
        /// <summary>Death time before the respawn (s). 1.0.</summary>
        public float DeathSeconds;
        /// <summary>Invulnerability after a respawn (s). 3.0.</summary>
        public float RespawnInvulnerableSeconds;
        /// <summary>No enemy starts a combo (Tell 1) until this long after a respawn (s). 1.5.</summary>
        public float EnemyHoldSeconds;
        /// <summary>Frozen before the move to SafeGround (s). 0.5.</summary>
        public float HazardReturnSeconds;
        /// <summary>Invulnerability after the move to SafeGround (s). 1.0.</summary>
        public float HazardInvulnerableSeconds;
        /// <summary>Standing still while drinking Tea (s). 0.4.</summary>
        public float TeaLockSeconds;
        /// <summary>Dream wake (DEV-14): the screen darkens after the death time (s). 0.6.</summary>
        public float DreamFadeOutSeconds;
        /// <summary>Dream wake: fully black; the area is reset at its start (s). 0.3.</summary>
        public float DreamBlackSeconds;
        /// <summary>Dream wake: the screen lightens on the Ash Shrine (s). 0.6.</summary>
        public float DreamFadeInSeconds;

        /// <summary>The values decided on 09/12/2026.</summary>
        public static LifeTimings Default => new LifeTimings
        {
            DeathSeconds = 1.0f,
            RespawnInvulnerableSeconds = 3.0f,
            EnemyHoldSeconds = 1.5f,
            HazardReturnSeconds = 0.5f,
            HazardInvulnerableSeconds = 1.0f,
            TeaLockSeconds = 0.4f,
            DreamFadeOutSeconds = 0.6f,
            DreamBlackSeconds = 0.3f,
            DreamFadeInSeconds = 0.6f,
        };

        /// <summary>Death time to the black screen of a dream wake (s): death + fade out.</summary>
        public double DreamResetDelay => Seconds(DeathSeconds) + Seconds(DreamFadeOutSeconds);
        /// <summary>The whole death phase of a dream wake (s): death + fade out + black + fade in.</summary>
        public double DreamWakeSeconds => DreamResetDelay + Seconds(DreamBlackSeconds) + Seconds(DreamFadeInSeconds);

        /// <summary>A tuning value in seconds as a double, without the float's tail (0.6f → 0.6, not 0.6000000238).</summary>
        public static double Seconds(float value) => Math.Round(value, 6);
    }

    /// <summary>
    /// The Disciple's death, respawn and hazard-return cycle, plus the controls lock and invulnerability that come with
    /// it (GDD 2.6, 2.7; DEV-08 spec B, D, E). Plain C# on the shared game clock.
    /// <list type="bullet">
    /// <item>Drinking Tea locks the controls for <see cref="LifeTimings.TeaLockSeconds"/> (<see cref="StartDrink"/>).</item>
    /// <item><see cref="BeginDeath"/>: <see cref="LifeTimings.DeathSeconds"/> locked and invulnerable, then
    /// <see cref="LifeEvent.Respawned"/> with the plan decided at death, then invulnerable for
    /// <see cref="LifeTimings.RespawnInvulnerableSeconds"/>. Enemies start no combo until the respawn +
    /// <see cref="LifeTimings.EnemyHoldSeconds"/> (<see cref="EnemiesHeldUntil"/>).</item>
    /// <item><see cref="BeginHazardReturn"/>: <see cref="LifeTimings.HazardReturnSeconds"/> locked and invulnerable, then
    /// <see cref="LifeEvent.ReturnedToSafeGround"/>, then invulnerable for max(what was left, <see cref="LifeTimings.HazardInvulnerableSeconds"/>).
    /// Enemies are not held.</item>
    /// <item>A <see cref="RespawnKind.DreamWake"/> death (DEV-14, GDD 2.7) lasts longer: death time, then
    /// <see cref="LifeTimings.DreamFadeOutSeconds"/> darkening, <see cref="LifeTimings.DreamBlackSeconds"/> black (at its
    /// start <see cref="LifeEvent.DreamReset"/>), <see cref="LifeTimings.DreamFadeInSeconds"/> lightening; then
    /// <see cref="LifeEvent.Respawned"/>. Locked and invulnerable throughout; the 3 s invulnerability and the 1.5 s enemy
    /// hold count from the end of the fade in. <see cref="ScreenDarkness"/> gives the fade.</item>
    /// </list>
    /// Phase ends are measured from the phase start, not from the frame that noticed them, so a long frame does not
    /// stretch the invulnerability.
    /// </summary>
    public sealed class PlayerLifeModel
    {
        private double _drinkLockUntil = double.NegativeInfinity;

        /// <summary>Creates a model, alive.</summary>
        public PlayerLifeModel(LifeTimings? timings = null) => Timings = timings ?? LifeTimings.Default;

        /// <summary>Durations; may change live (a running phase keeps its end time).</summary>
        public LifeTimings Timings { get; set; }
        /// <summary>Current state.</summary>
        public LifeState State { get; private set; } = LifeState.Alive;
        /// <summary>When the current Dying / HazardReturn phase ends (NaN while Alive).</summary>
        public double StateEndsAt { get; private set; } = double.NaN;
        /// <summary>Invulnerable until this time while Alive (respawn, SafeGround).</summary>
        public double InvulnerableUntil { get; private set; } = double.NegativeInfinity;
        /// <summary>No enemy may play a new Tell 1 before this time (death + death time + hold).</summary>
        public double EnemiesHeldUntil { get; private set; } = double.NegativeInfinity;
        /// <summary>When the last respawn happened (negative infinity before any).</summary>
        public double LastRespawnTime { get; private set; } = double.NegativeInfinity;
        /// <summary>The respawn decided at death (valid while Dying and in the Tick that returns Respawned).</summary>
        public RespawnPlan PendingRespawn { get; private set; }
        /// <summary>The black-screen time of a dream wake (NaN when the death is not one).</summary>
        public double DreamResetAt { get; private set; } = double.NaN;
        /// <summary>True from <see cref="LifeEvent.DreamReset"/> until the respawn (the Disciple is at the Ash Shrine).</summary>
        public bool DreamResetDone { get; private set; }
        /// <summary>True while dying towards a dream wake.</summary>
        public bool IsDreamWaking => State == LifeState.Dying && PendingRespawn.Kind == RespawnKind.DreamWake;

        /// <summary>The SafeGround point of a hazard return (valid while HazardReturn and in the Tick that returns ReturnedToSafeGround).</summary>
        public Vector2 PendingSafePoint { get; private set; }

        /// <summary>True when playing (not dying, not returning to SafeGround).</summary>
        public bool IsAlive => State == LifeState.Alive;

        /// <summary>True while the Disciple stands drinking.</summary>
        public bool IsDrinking(double now) => State == LifeState.Alive && now < _drinkLockUntil;

        /// <summary>True while no player input may act: drinking, dying or returning to SafeGround.</summary>
        public bool ControlsLocked(double now) => State != LifeState.Alive || now < _drinkLockUntil;

        /// <summary>True while no hit hurts: dying, returning to SafeGround, or after a respawn / return.</summary>
        public bool IsInvulnerable(double now) => State != LifeState.Alive || now < InvulnerableUntil;

        /// <summary>Seconds of respawn / SafeGround invulnerability left while Alive (0 when none).</summary>
        public double InvulnerableRemaining(double now) =>
            State == LifeState.Alive ? Math.Max(0.0, InvulnerableUntil - now) : 0.0;

        /// <summary>True during the first <see cref="LifeTimings.EnemyHoldSeconds"/> after a respawn (the "appearing" look).</summary>
        public bool IsAppearing(double now) =>
            State == LifeState.Alive && now >= LastRespawnTime && now < LastRespawnTime + Timings.EnemyHoldSeconds;

        /// <summary>
        /// How dark the screen is at <paramref name="now"/>, 0..1 (DEV-14): rises over the fade out after the death time of a
        /// dream wake, 1 while black, falls over the fade in. 0 otherwise.
        /// </summary>
        public float ScreenDarkness(double now)
        {
            if (!IsDreamWaking) return 0f;
            double fadeOut = LifeTimings.Seconds(Timings.DreamFadeOutSeconds);
            double fadeIn = LifeTimings.Seconds(Timings.DreamFadeInSeconds);
            double outStart = DreamResetAt - fadeOut;
            if (now < outStart) return 0f;
            if (now < DreamResetAt) return fadeOut <= 0.0 ? 1f : (float)((now - outStart) / fadeOut);
            double inStart = DreamResetAt + LifeTimings.Seconds(Timings.DreamBlackSeconds);
            if (now < inStart) return 1f;
            if (fadeIn <= 0.0) return 0f;
            return (float)Math.Max(0.0, Math.Min(1.0, 1.0 - (now - inStart) / fadeIn));
        }

        /// <summary>A drink started at <paramref name="now"/>: the controls lock for the Tea lock time.</summary>
        public void StartDrink(double now) => _drinkLockUntil = now + Timings.TeaLockSeconds;

        /// <summary>Health reached 0 at <paramref name="now"/>. Ignored while already dying.</summary>
        public bool BeginDeath(double now, in RespawnPlan plan)
        {
            if (State == LifeState.Dying) return false;
            State = LifeState.Dying;
            bool dream = plan.Kind == RespawnKind.DreamWake;
            StateEndsAt = now + (dream ? Timings.DreamWakeSeconds : Timings.DeathSeconds);
            DreamResetAt = dream ? now + Timings.DreamResetDelay : double.NaN;
            DreamResetDone = false;
            _drinkLockUntil = double.NegativeInfinity;
            InvulnerableUntil = double.NegativeInfinity;
            EnemiesHeldUntil = StateEndsAt + Timings.EnemyHoldSeconds;
            PendingRespawn = plan;
            return true;
        }

        /// <summary>A pit or spikes hurt without killing at <paramref name="now"/>. Ignored unless Alive.</summary>
        public bool BeginHazardReturn(double now, Vector2 safePoint)
        {
            if (State != LifeState.Alive) return false;
            State = LifeState.HazardReturn;
            StateEndsAt = now + Timings.HazardReturnSeconds;
            _drinkLockUntil = double.NegativeInfinity;
            PendingSafePoint = safePoint;
            return true;
        }

        /// <summary>Ends the current phase when its time is up. Call every frame.</summary>
        public LifeEvent Tick(double now)
        {
            if (State == LifeState.Dying && !DreamResetDone && !double.IsNaN(DreamResetAt) && now >= DreamResetAt - 1e-9)
            {
                DreamResetDone = true;
                return LifeEvent.DreamReset; // the end, if also reached, comes at the next tick
            }
            if (State == LifeState.Alive || now < StateEndsAt) return LifeEvent.None;
            double end = StateEndsAt;
            LifeState finished = State;
            State = LifeState.Alive;
            StateEndsAt = double.NaN;
            if (finished == LifeState.Dying)
            {
                LastRespawnTime = end;
                DreamResetAt = double.NaN;
                InvulnerableUntil = end + Timings.RespawnInvulnerableSeconds;
                return LifeEvent.Respawned;
            }
            // Keep the longer one: a fall during the 3 s after a respawn does not shorten it (E5, playtest 1).
            InvulnerableUntil = Math.Max(InvulnerableUntil, end + Timings.HazardInvulnerableSeconds);
            return LifeEvent.ReturnedToSafeGround;
        }
    }
}
