using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// One background layer that scrolls slower than the level (ART-08): a SpriteRenderer (Tiled, pivot Bottom) moved every
    /// frame after the camera (<see cref="ParallaxMath"/>). Heights are measured from the parent, which stands on the main
    /// floor of the area and never moves. One background per scene, not a child of the camera. Prefab:
    /// Prefabs/World/Background_Area1.prefab.
    /// </summary>
    [DefaultExecutionOrder(200)] // after GameCamera (0) and the CinemachineBrain (100) have moved the camera
    [DisallowMultipleComponent]
    public sealed class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("The repeated image; its sprite's width is the repeat.")]
        [SerializeField] private SpriteRenderer image;
        [Tooltip("0 = still in the world, 1 = stuck to the camera.")]
        [SerializeField, Range(0f, 1f)] private float scrollX = 0.9f;
        [Tooltip("0 = still in the world, 1 = stuck to the camera.")]
        [SerializeField, Range(0f, 1f)] private float scrollY = 0.95f;
        [Tooltip("Bottom of the image above the main floor (the parent), u, while the camera is at Reference Y.")]
        [SerializeField] private float baseY;
        [Tooltip("Camera height above the main floor (the parent), u, at which the image stands at Base Y.")]
        [SerializeField] private float referenceY = 4.625f;

        private Camera _camera;

        /// <summary>The repeated image.</summary>
        public SpriteRenderer Image => image;
        /// <summary>Scroll factors (x, y): 0 = still in the world, 1 = stuck to the camera.</summary>
        public Vector2 Scroll => new Vector2(scrollX, scrollY);
        /// <summary>Bottom of the image above the main floor at <see cref="ReferenceY"/>, u.</summary>
        public float BaseY => baseY;
        /// <summary>Camera height above the main floor the base is given for, u.</summary>
        public float ReferenceY => referenceY;

        /// <summary>Sets the data (tests, builders).</summary>
        public void Configure(SpriteRenderer renderer, Vector2 scroll, float bottomY, float cameraReferenceY)
        {
            image = renderer;
            scrollX = scroll.x;
            scrollY = scroll.y;
            baseY = bottomY;
            referenceY = cameraReferenceY;
        }

        /// <summary>Puts the layer where it belongs for a camera at <paramref name="camera"/> (every frame; tests and captures).</summary>
        public void Apply(Vector2 camera)
        {
            Vector2 origin = transform.parent != null ? (Vector2)transform.parent.position : Vector2.zero;
            float width = image != null && image.sprite != null ? image.sprite.bounds.size.x : 0f;
            transform.position = new Vector3(
                ParallaxMath.LayerX(camera.x, origin.x, scrollX, width),
                ParallaxMath.LayerY(camera.y, origin.y + baseY, origin.y + referenceY, scrollY),
                transform.position.z);
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera != null) Apply(_camera.transform.position);
        }
    }
}
