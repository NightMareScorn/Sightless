namespace Sightless.Core.Timing
{
    /// <summary>
    /// The one shared game clock (tech doc §2.1 "Một đồng hồ chung"). Every timing-critical
    /// value (tell scheduling, attack Active start, input press times) is expressed on this
    /// timeline so sound, visuals and judgement never drift apart. Inject this interface
    /// rather than reading <c>AudioSettings.dspTime</c> directly so logic stays testable.
    /// </summary>
    public interface IGameClock
    {
        /// <summary>Current time in seconds on the DSP (audio) timeline.</summary>
        double Now { get; }

        /// <summary>
        /// The dsp time (what <c>AudioSource.PlayScheduled</c> takes) of the game time <paramref name="gameTime"/>. Equal to it
        /// unless the clock stops while the game is paused (<see cref="GamePause"/>).
        /// </summary>
        double ToDspTime(double gameTime) => gameTime;
    }
}
