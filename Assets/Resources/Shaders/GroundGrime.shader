// A grubby base over pavements, gutters and alleys: multiplies what is under it by a dirt tint, so it only
// ever darkens, keeps the real shadows and lighting underneath, and fades back to clean (white) in fog.
// v = 0 is the dirty edge (a kerb or a wall), fading off by v = 1; u tiles along the strip.
Shader "PalmCity/GroundGrime"
{
    Properties
    {
        _MainTex ("Dirt (rgb multiply)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 col = fixed4(tex2D(_MainTex, i.uv).rgb, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(1, 1, 1, 1));
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
