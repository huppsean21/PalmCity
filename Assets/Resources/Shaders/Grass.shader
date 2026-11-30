// Blades of grass: drawn in huge numbers with GPU instancing, swaying in the wind,
// darker at the root and lighter at the tip.
Shader "PalmCity/Grass"
{
    Properties
    {
        _BaseColor ("Root colour", Color) = (0.06, 0.17, 0.04, 1)
        _TipColor ("Tip colour", Color) = (0.30, 0.47, 0.16, 1)
        _Wind ("Wind strength", Float) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.0

        fixed4 _BaseColor;
        fixed4 _TipColor;
        float _Wind;

        struct Input
        {
            float bladeHeight;
            float tint;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);

            float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            float h = v.texcoord.y;

            // two overlapping waves, so the field doesn't move in unison
            float phase = worldPos.x * 0.35 + worldPos.z * 0.27;
            float sway = sin(_Time.y * 1.7 + phase) * 0.6 + sin(_Time.y * 3.3 + phase * 2.3) * 0.4;
            float3 push = float3(0.8, 0.0, 0.6) * (sway * _Wind * h * h);
            v.vertex.xyz += mul(unity_WorldToObject, float4(push, 0.0)).xyz;

            o.bladeHeight = h;
            float2 cell = floor(worldPos.xz * 0.7);
            o.tint = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed3 c = lerp(_BaseColor.rgb, _TipColor.rgb, IN.bladeHeight);
            c *= 0.82 + 0.36 * IN.tint;
            o.Albedo = c;
            o.Emission = c * 0.10 * IN.bladeHeight;   // light coming through the blade
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack Off
}
