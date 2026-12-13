namespace Sightless.Enemies
{
    /// <summary>What the Tell glint shows in one frame.</summary>
    public readonly struct GlintPose
    {
        /// <summary>True while the glint is drawn.</summary>
        public readonly bool Visible;
        /// <summary>Size factor (1 = the sprite's own size).</summary>
        public readonly float Scale;
        /// <summary>Opacity, 0..1.</summary>
        public readonly float Alpha;

        /// <summary>Creates a pose.</summary>
        public GlintPose(bool visible, float scale, float alpha)
        {
            Visible = visible;
            Scale = scale;
            Alpha = alpha;
        }

        /// <summary>Not drawn.</summary>
        public static GlintPose Hidden => new GlintPose(false, 0f, 0f);

        /// <inheritdoc />
        public override string ToString() => Visible ? $"glint x{Scale:0.##} a{Alpha:0.##}" : "hidden";
    }

    /// <summary>
    /// The white glint above an enemy at the glint moment of each attack (DEV-27; GDD v2.2 3.1, 4.1: the eye says when). Plain
    /// C# on the game clock. The same for every attack and enemy: it knows nothing of either.
    /// <list type="bullet">
    /// <item><see cref="Trigger"/> with the glint moment (T − 0.25 s): it lasts <see cref="Seconds"/> from that moment, so it
    /// ends on time even when the frame that announced it came a little late.</item>
    /// <item>The first frame after a trigger shows it whole (size 1, fully opaque); after that it shrinks to
    /// <see cref="EndScale"/> and fades out linearly until it ends.</item>
    /// <item>A new trigger replaces the running glint.</item>
    /// </list>
    /// </summary>
    public sealed class TellGlintModel
    {
        private double _start = double.NaN;
        private bool _fresh;

        /// <summary>Creates a model.</summary>
        /// <param name="seconds">How long one glint lasts (s). DEV-27: 0.2.</param>
        /// <param name="endScale">Size at the end, as a factor of the start. DEV-27 Q4: 0.5.</param>
        public TellGlintModel(double seconds, float endScale)
        {
            Seconds = seconds;
            EndScale = endScale;
        }

        /// <summary>Length of one glint (s). May be changed live.</summary>
        public double Seconds { get; set; }
        /// <summary>Size at the end. May be changed live.</summary>
        public float EndScale { get; set; }

        /// <summary>Starts a glint at <paramref name="glintTime"/> (game clock).</summary>
        public void Trigger(double glintTime)
        {
            _start = glintTime;
            _fresh = true;
        }

        /// <summary>No glint (respawn, disable).</summary>
        public void Reset()
        {
            _start = double.NaN;
            _fresh = false;
        }

        /// <summary>The pose at <paramref name="now"/>. Call once per frame: the first call after a trigger is the whole glint.</summary>
        public GlintPose Evaluate(double now)
        {
            if (double.IsNaN(_start) || now < _start - 1e-9 || now >= _start + Seconds)
            {
                if (!double.IsNaN(_start) && now >= _start + Seconds) _fresh = false;
                return GlintPose.Hidden;
            }
            if (_fresh)
            {
                _fresh = false;
                return new GlintPose(true, 1f, 1f);
            }
            double k = Seconds > 1e-9 ? (now - _start) / Seconds : 1.0;
            float kf = k <= 0.0 ? 0f : k >= 1.0 ? 1f : (float)k;
            return new GlintPose(true, 1f + (EndScale - 1f) * kf, 1f - kf);
        }
    }
}
