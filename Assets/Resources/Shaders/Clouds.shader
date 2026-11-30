// A drifting cloud layer high above the city, drawn on one big sheet.
Shader "PalmCity/Clouds"
{
    Properties
    {
        _MainTex ("Noise", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Cover ("Clear sky amount", Range(0, 1)) = 0.52
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Cover;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.worldPos.xz * 0.00035 + _Time.y * float2(0.0012, 0.0005);
                float n = tex2D(_MainTex, p).r * 0.55
                        + tex2D(_MainTex, p * 2.7 + 0.3).r * 0.28
                        + tex2D(_MainTex, p * 7.1 + 0.7).r * 0.17;

                float a = smoothstep(_Cover, _Cover + 0.22, n);
                float away = length(i.worldPos.xz - _WorldSpaceCameraPos.xz);
                a *= saturate(1.0 - away / 2600.0);

                float shade = lerp(0.80, 1.0, smoothstep(_Cover, _Cover + 0.45, n));
                return fixed4(_Color.rgb * shade, a * _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
