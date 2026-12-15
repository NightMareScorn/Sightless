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
    /// at 0, so it never blocks anything while clear.
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private Image image;

        private readonly List<Func<float>> _sources = new List<Func<float>>();

        /// <summary>The darkness drawn last, 0..1.</summary>
        public float Darkness { get; private set; }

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

        private void LateUpdate()
        {
            Darkness = Current();
            if (image == null) return;
            bool show = Darkness > 0f;
            if (image.enabled != show) image.enabled = show;
            if (show) image.color = new Color(0f, 0f, 0f, Darkness);
        }
    }
}
