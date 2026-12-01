// Distant street lamps as glowing points (like Project2DFX's far lights): a real bulb is a few centimetres, so beyond
// ~100 m it shrinks below a pixel and the avenue vanishes into the dark. Each lamp here is a camera-facing quad whose
// size grows with distance so it always reads as a point of light. Additive, hidden behind buildings by the depth
// buffer, faded in from 90 m and out again by 450 m.
Shader "PalmCity/FarLamps"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.8, 0.52, 1)
        _Level ("Level (0 off, 1 full night)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Level;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 centre = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float3 toCam = _WorldSpaceCameraPos - centre;
                float dist = length(toCam);
                float size = max(0.45, dist * 0.0042);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 p = centre + (right * (v.uv.x * 2.0 - 1.0) + up * (v.uv.y * 2.0 - 1.0)) * size;
                o.pos = UnityWorldToClipPos(float4(p, 1.0));
                o.uv = v.uv * 2.0 - 1.0;
                o.a = _Level * smoothstep(90.0, 160.0, dist) * (1.0 - smoothstep(380.0, 460.0, dist));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float g = exp(-r2 * 6.0) + 0.25 * exp(-r2 * 1.6);
                g *= step(r2, 1.0);
                return fixed4(_Color.rgb * g * i.a * 2.2, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
