// The Disciple's narrow sight (LD-02): the same curve as VisionVignette.DarknessAt, worked out per pixel.
// A dark gradient over a dark scene only has a dozen 8-bit levels, so it shows as rings whatever the texture: each pixel
// gets a noise of about half a level up or down, which breaks the rings and cannot be seen on bright pixels.
Shader "Sightless/UI/Vision Vignette"
{
    Properties
    {
        [HideInInspector] _MainTex ("Unused (RawImage needs it)", 2D) = "white" {}
        _Color ("Colour of the dark", Color) = (0.043, 0.039, 0.071, 1)
        _ClearRadius ("Clear radius, half screens", Range(0, 1.4)) = 0.45
        _EdgeAlpha ("Darkness of the corners", Range(0, 1)) = 0.8
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            #define CORNER 1.41421356
            // One 8-bit level of the dark tones (blue is the brightest), in the colour space the blend is done in.
            #ifdef UNITY_COLORSPACE_GAMMA
                #define LEVEL float3(0.0039, 0.0039, 0.0039)
            #else
                #define LEVEL float3(0.0005, 0.0005, 0.0007)
            #endif

            fixed4 _Color;
            float _ClearRadius, _EdgeAlpha;

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings Vert(Input v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = v.uv * 2.0 - 1.0;
                return o;
            }

            // Interleaved gradient noise (Jimenez 2014): even, and it stands still.
            float Noise(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

            float4 Frag(Varyings i) : SV_Target
            {
                float t = saturate((length(i.p) - _ClearRadius) / max(1e-4, CORNER - _ClearRadius));
                float dark = _EdgeAlpha * t * t * (3.0 - 2.0 * t);
                // As ScreenFader.AlphaFor: what makes the screen look this dark when the blend is done in linear light.
                #ifdef UNITY_COLORSPACE_GAMMA
                    float a = dark;
                #else
                    float a = 1.0 - GammaToLinearSpaceExact(1.0 - dark);
                #endif
                // Centred on 0, so the mean stays right; never more than the colour it is added to, as a negative one is cut.
                float3 colour = _Color.rgb * a;
                float3 noise = (Noise(floor(i.pos.xy)) - 0.5) * min(LEVEL, 2.0 * colour);
                return float4(colour + noise, a);
            }
            ENDCG
        }
    }
}
