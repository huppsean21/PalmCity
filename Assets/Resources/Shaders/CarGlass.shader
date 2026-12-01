// Car windows: tinted, see-through glass (the driver shows through, San Andreas style) that turns mirror-like
// at a glancing angle. Reflections and highlights stay at full strength while the tint itself fades (premultiplied).
Shader "PalmCity/CarGlass"
{
    Properties
    {
        _Color ("Tint (alpha = how dark face-on)", Color) = (0.17, 0.21, 0.25, 0.38)
        _Glossiness ("Smoothness", Range(0, 1)) = 0.95
        _Metallic ("Metallic", Range(0, 1)) = 0.15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        LOD 200
        ZWrite Off
        Cull Back

        CGPROGRAM
        #pragma surface surf Standard alpha:premul
        #pragma target 3.0

        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        struct Input { float3 viewDir; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            half f = 1.0 - saturate(dot(normalize(IN.viewDir), o.Normal));
            o.Alpha = lerp(_Color.a, 0.9, f * f * f);
        }
        ENDCG
    }
    FallBack "Transparent/VertexLit"
}
