using System.Collections.Generic;
using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// The background of an area (ART-08): put this object on the area's main floor (its y is the floor's top), one per
    /// scene, not under the camera. Its <see cref="ParallaxLayer"/> children follow the camera; the Underground block (Night,
    /// drawn before the layers) stands still with its top at <see cref="GroundY"/>, so no sky shows in the rooms below.
    /// Prefab: Prefabs/World/Background_Area1.prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParallaxBackground : MonoBehaviour
    {
        [Tooltip("Top of the solid Underground block above this object (the main floor), u. Everything behind the level below it is Night.")]
        [SerializeField] private float groundY = -1f;
        [SerializeField] private SpriteRenderer underground;
        [SerializeField] private ParallaxLayer[] layers = System.Array.Empty<ParallaxLayer>();

        /// <summary>Top of the Underground block above this object, u.</summary>
        public float GroundY => groundY;
        /// <summary>The solid block below the ground.</summary>
        public SpriteRenderer Underground => underground;
        /// <summary>The layers, farthest first.</summary>
        public IReadOnlyList<ParallaxLayer> Layers => layers;

        /// <summary>Sets the parts (builders).</summary>
        public void SetParts(SpriteRenderer undergroundBlock, params ParallaxLayer[] parallaxLayers)
        {
            underground = undergroundBlock;
            layers = parallaxLayers;
            PlaceUnderground();
        }

        /// <summary>Moves the top of the Underground block to <paramref name="value"/> above this object, u.</summary>
        public void SetGroundY(float value)
        {
            groundY = value;
            PlaceUnderground();
        }

        /// <summary>Puts every layer where it belongs for a camera at <paramref name="camera"/> (captures and tests; in play
        /// each layer follows the main camera by itself).</summary>
        public void Apply(Vector2 camera)
        {
            foreach (ParallaxLayer layer in layers)
                if (layer != null) layer.Apply(camera);
        }

        private void OnValidate() => PlaceUnderground();

        private void PlaceUnderground()
        {
            if (underground == null) return;
            Transform t = underground.transform; // a 1 u sprite, pivot Center, scaled to the block's size
            t.localPosition = new Vector3(t.localPosition.x, groundY - t.localScale.y * 0.5f, 0f);
        }
    }
}
