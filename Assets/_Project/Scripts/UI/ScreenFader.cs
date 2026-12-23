using System;
using System.Collections.Generic;
using Sightless.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// A black image over the whole screen, HUD included (DEV-14): as dark as the darkest of its sources, the dream wake of
    /// <see cref="PlayerHealth.ScreenDarkness"/> and any added with <see cref="AddSource"/> (the Shrine teleport). Hidden
    /// at 0, so it never blocks anything while clear. The project renders in Linear color space, where a black Image of
    /// alpha a only darkens what it covers to (1 − a) in linear light: alpha 0.5 looks about 30 % darker, not half black. So
    /// the alpha is <see cref="AlphaFor"/>: what makes the screen look <c>darkness</c> dark (its sRGB values × (1 − darkness)).
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private Image image;

        private readonly List<Func<float>> _sources = new List<Func<float>>();

        /// <summary>The darkness drawn last, 0..1.</summary>
        public float Darkness { get; private set; }

        /// <summary>Makes a fader without a scene (the main menu, the ending): its own canvas at <paramref name="sortingOrder"/> under <paramref name="parent"/>.</summary>
        public static ScreenFader Create(Transform parent, int sortingOrder)
        {
            var go = new GameObject("Screen fade canvas");
            go.transform.SetParent(parent, false);
            Menu.MenuUi.AddCanvas(go, sortingOrder);
            var fader = go.AddComponent<ScreenFader>();
            fader.image = Menu.MenuUi.AddPanel(go.transform, "Screen fade", Color.black);
            fader.image.enabled = false;
            return fader;
        }

        /// <summary>Adds a darkness source (0..1).</summary>
        public void AddSource(Func<float> source)
        {
            if (source != null && !_sources.Contains(source)) _sources.Add(source);
        }

        /// <summary>Removes a source added with <see cref="AddSource"/>.</summary>
        public void RemoveSource(Func<float> source) => _sources.Remove(source);

        /// <summary>The darkest of the sources now, 0..1.</summary>
        public float Current()
        {
            float d = health != null ? health.ScreenDarkness : 0f;
            foreach (Func<float> s in _sources) d = Mathf.Max(d, s());
            return Mathf.Clamp01(d);
        }

        /// <summary>
        /// The alpha of the black Image that makes the screen look <paramref name="darkness"/> dark: the darkness itself in
        /// Gamma color space; in Linear color space 1 − (1 − darkness) taken to linear (alpha 0.5 → 0.79), as the blend is
        /// done in linear light.
        /// </summary>
        public static float AlphaFor(float darkness, bool linearColorSpace)
        {
            float d = Mathf.Clamp01(darkness);
            return linearColorSpace ? 1f - Mathf.GammaToLinearSpace(1f - d) : d;
        }

        private void LateUpdate() => Apply(Current(), QualitySettings.activeColorSpace == ColorSpace.Linear);

        /// <summary>Draws <paramref name="darkness"/>: the Image on with its alpha above 0, off at 0 (also for tests).</summary>
        public void Apply(float darkness, bool linearColorSpace)
        {
            Darkness = Mathf.Clamp01(darkness);
            if (image == null) return;
            bool show = Darkness > 0f;
            if (image.enabled != show) image.enabled = show;
            if (show) image.color = new Color(0f, 0f, 0f, AlphaFor(Darkness, linearColorSpace));
        }
    }
}
