using Sightless.Core.Timing;

namespace Sightless.Tests.Combat
{
    /// <summary>Manually driven <see cref="IGameClock"/> for deterministic combat tests.</summary>
    public sealed class FakeClock : IGameClock
    {
        /// <summary>Creates a clock at <paramref name="start"/> seconds.</summary>
        public FakeClock(double start = 0.0) => Now = start;

        /// <inheritdoc />
        public double Now { get; set; }
    }
}
