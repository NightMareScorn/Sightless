using System;

namespace Sightless.Dialogue
{
    /// <summary>
    /// The CALL line (GDD 2.9, 5.2; DEV-06 spec B): shown whole at once with one blip, gone after 1.0 s, never waits for a
    /// key and never locks. A new CALL replaces the one shown at once. Pure; the caller passes unscaled time.
    /// </summary>
    public sealed class CallChannel
    {
        /// <summary>Blips a CALL plays (spec B: one, whatever its length).</summary>
        public const int BLIPS_PER_CALL = 1;

        private const double TIME_EPS = 1e-6; // Seconds is a float
        private double _shownAt;

        /// <summary>How long a CALL stays, s.</summary>
        public float Seconds { get; set; } = 1f;
        /// <summary>The CALL shown, or null.</summary>
        public DialogueLine Current { get; private set; }
        /// <summary>When the current CALL appeared.</summary>
        public double ShownAt => _shownAt;
        /// <summary>A CALL never locks the controls.</summary>
        public bool IsLocking => false;

        /// <summary>A CALL appeared (it replaces any other).</summary>
        public event Action<DialogueLine> Shown;
        /// <summary>The CALL timed out or was cleared.</summary>
        public event Action Hidden;

        /// <summary>Shows <paramref name="line"/> at <paramref name="now"/>; returns the blips to play (1).</summary>
        public int Show(DialogueLine line, double now)
        {
            if (line == null) return 0;
            Current = line;
            _shownAt = now;
            Shown?.Invoke(line);
            return BLIPS_PER_CALL;
        }

        /// <summary>True while a CALL is shown at <paramref name="now"/>.</summary>
        public bool IsShowing(double now) => Current != null && now - _shownAt < Seconds - TIME_EPS;

        /// <summary>Hides the CALL once its time is up.</summary>
        public void Tick(double now)
        {
            if (Current != null && !IsShowing(now)) Clear();
        }

        /// <summary>Hides the CALL now.</summary>
        public void Clear()
        {
            if (Current == null) return;
            Current = null;
            Hidden?.Invoke();
        }
    }
}
