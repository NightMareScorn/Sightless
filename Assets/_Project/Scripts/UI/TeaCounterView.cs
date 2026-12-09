using Sightless.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Sightless.UI
{
    /// <summary>
    /// "Tea × N" on the HUD (GDD 2.6; art bible §7; DEV-08 spec C): a round Gold icon on a Shadow tile and the charges left
    /// in White; with no charge left the icon turns Mist grey.
    /// </summary>
    public sealed class TeaCounterView : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private Image icon;
        [SerializeField] private Text label;

        private int _shown = -1;

        /// <summary>The label for <paramref name="charges"/>, e.g. "× 2".</summary>
        public static string Label(int charges) => $"× {charges}";

        private void LateUpdate()
        {
            if (health == null || health.Model == null) return;
            int charges = health.Model.TeaCharges;
            if (charges == _shown) return;
            _shown = charges;
            if (label != null) label.text = Label(charges);
            if (icon != null) icon.color = charges > 0 ? (Color)HudPalette.Gold : HudPalette.MistGrey;
        }
    }
}
