// Far-off mountains: lit like the ground, but with a thinner haze of their own so the ridgelines
// still show through the smog kilometres away, the way the hills behind Los Santos do.
Shader "PalmCity/FarHills"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Ground", 2D) = "white" {}
        _DetailAlbedoMap ("Macro patches", 2D) = "grey" {}
        _HazeScale ("Haze scale", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert finalcolor:haze nofog noforwardadd
        #pragma target 3.0
        sampler2D _MainTex;
        sampler2D _DetailAlbedoMap;
        float4 _DetailAlbedoMap_ST;
        fixed4 _Color;
        float _HazeScale;
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; };

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed3 c = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb * IN.color.rgb;
            c *= tex2D(_DetailAlbedoMap, IN.worldPos.xz * 0.0015).rgb * 2.0;
            o.Albedo = c;
        }

        void haze (Input IN, SurfaceOutput o, inout fixed4 color)
        {
            float d = distance(IN.worldPos, _WorldSpaceCameraPos);
            float f = d * unity_FogParams.x * _HazeScale;
            float k = saturate(exp2(-f * f));
            color.rgb = lerp(unity_FogColor.rgb, color.rgb, k);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
