using Sightless.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// The boss health bar of the HUD (DEV-15 §5): 200 × 4 px at the bottom centre of the 640 × 360 canvas, the boss's name just
    /// above it. The fill follows the boss's health at once; the bar shows from <see cref="Show"/> to <see cref="Hide"/>.
    /// The model is <see cref="BossHealthBarModel"/>.
    /// </summary>
    public sealed class BossHealthBarView : MonoBehaviour
    {
        [SerializeField] private RhythmEnemy boss;
        [Tooltip("Everything of the bar (shown and hidden as a whole).")]
        [SerializeField] private GameObject root;
        [Tooltip("The fill: anchored left, its width is set in pixels.")]
        [SerializeField] private RectTransform fill;

        private BossHealthBarModel _model;

        /// <summary>The model (made on first use from the boss's health).</summary>
        public BossHealthBarModel Model => _model ??= new BossHealthBarModel(boss != null && boss.Health != null ? boss.Health.Max : 1);

        /// <summary>Shows the bar at the boss's health now.</summary>
        public void Show()
        {
            Model.SetHealth(boss != null && boss.Health != null ? boss.Health.Current : Model.Max);
            Model.Show();
            Apply();
        }

        /// <summary>Hides the bar (death fade).</summary>
        public void Hide()
        {
            Model.Hide();
            Apply();
        }

        /// <summary>Full and hidden (the dream wake).</summary>
        public void ResetBar()
        {
            Model.Reset();
            Apply();
        }

        private void Start() => Apply();

        private void LateUpdate()
        {
            if (boss == null || boss.Health == null || !Model.Visible) return;
            Model.SetHealth(boss.Health.Current);
            Apply();
        }

        private void Apply()
        {
            if (root != null && root.activeSelf != Model.Visible) root.SetActive(Model.Visible);
            if (fill != null) fill.sizeDelta = new Vector2(Model.FillPx, fill.sizeDelta.y);
        }
    }
}
