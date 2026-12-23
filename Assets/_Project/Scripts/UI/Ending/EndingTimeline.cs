using System;

namespace Sightless.UI
{
    /// <summary>
    /// When things happen in the ending (DEV-17) as plain C#: each line has a time and fades in, everything fades out before
    /// the credits. <see cref="Next"/> jumps to the time of the next line, so what follows keeps its distance to that line.
    /// Times are seconds from the start of the scene.
    /// </summary>
    public sealed class EndingTimeline
    {
        private readonly float[] _lineTimes;
        private readonly float _lineFade, _fadeOutStart, _creditsAt, _inputDelay;
        private double _now;
        private bool _skipped;

        /// <summary>Creates a timeline.</summary>
        public EndingTimeline(float[] lineTimes, float lineFade, float fadeOutStart, float creditsAt, float inputDelay)
        {
            _lineTimes = lineTimes ?? Array.Empty<float>();
            _lineFade = lineFade;
            _fadeOutStart = fadeOutStart;
            _creditsAt = creditsAt;
            _inputDelay = inputDelay;
        }

        /// <summary>Lines shown so far.</summary>
        public int ShownLines
        {
            get
            {
                int n = 0;
                while (n < _lineTimes.Length && _now >= _lineTimes[n] - 1e-6) n++;
                return n;
            }
        }

        /// <summary>True when the credits open.</summary>
        public bool IsOver => _skipped || _now >= _creditsAt - 1e-6;

        /// <summary>Darkness of the fade-out, 0..1.</summary>
        public float Darkness => Ramp(_fadeOutStart, _creditsAt - _fadeOutStart);

        /// <summary>Alpha of line <paramref name="index"/>, 0..1.</summary>
        public float LineAlpha(int index) => Ramp(_lineTimes[index], _lineFade);

        /// <summary>Time goes on.</summary>
        public void Advance(float seconds) => _now += seconds;

        /// <summary>E: the next line now, or the credits after the last one. Ignored at the very start.</summary>
        public void Next()
        {
            if (_now < _inputDelay - 1e-6) return;
            int shown = ShownLines;
            if (shown < _lineTimes.Length) _now = _lineTimes[shown];
            else _skipped = true;
        }

        private float Ramp(float start, float length)
        {
            if (length <= 0f) return _now >= start ? 1f : 0f;
            return (float)Math.Max(0.0, Math.Min(1.0, (_now - start) / length));
        }
    }
}
