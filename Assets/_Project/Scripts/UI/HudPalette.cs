using UnityEngine;

namespace Sightless.UI
{
    /// <summary>
    /// The HUD colours, from the ART-01 palette (<c>Assets/_Project/Art/palette.png</c>; art bible §4, §7). The two UI-only
    /// colours (Recovery, Mist grey) are used nowhere else.
    /// </summary>
    public static class HudPalette
    {
        /// <summary>White #f4f2fa: UI text.</summary>
        public static readonly Color32 White = new Color32(0xf4, 0xf2, 0xfa, 0xff);
        /// <summary>Shadow #2c2b3a: bar background, icon tile.</summary>
        public static readonly Color32 Shadow = new Color32(0x2c, 0x2b, 0x3a, 0xff);
        /// <summary>Void #0b0a12: the segment marks.</summary>
        public static readonly Color32 Void = new Color32(0x0b, 0x0a, 0x12, 0xff);
        /// <summary>Bamboo #5f8f5c: health.</summary>
        public static readonly Color32 Bamboo = new Color32(0x5f, 0x8f, 0x5c, 0xff);
        /// <summary>Danger #e0554a: health at or under 20%.</summary>
        public static readonly Color32 Danger = new Color32(0xe0, 0x55, 0x4a, 0xff);
        /// <summary>Recovery #e8913a (UI only): the orange health of DEV-24.</summary>
        public static readonly Color32 Recovery = new Color32(0xe8, 0x91, 0x3a, 0xff);
        /// <summary>Gold #e8b54d: Tea.</summary>
        public static readonly Color32 Gold = new Color32(0xe8, 0xb5, 0x4d, 0xff);
        /// <summary>Mist grey #a4a3ac (UI only): secondary or disabled (no Tea left).</summary>
        public static readonly Color32 MistGrey = new Color32(0xa4, 0xa3, 0xac, 0xff);
    }
}
