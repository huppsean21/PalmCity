// Blades of grass: drawn in huge numbers with GPU instancing, swaying in the wind,
// darker at the root and lighter at the tip.
Shader "PalmCity/Grass"
{
    Properties
    {
        _BaseColor ("Root colour", Color) = (0.06, 0.17, 0.04, 1)
        _TipColor ("Tip colour", Color) = (0.30, 0.47, 0.16, 1)
        _DryColor ("Dry patch colour", Color) = (0.52, 0.47, 0.26, 1)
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
        fixed4 _DryColor;
        float _Wind;

        struct Input
        {
            float bladeHeight;
            float tint;
            float dry;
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

            // big patches of dry, yellowed grass and lusher green, from smooth value noise over the ground
            float2 q = worldPos.xz * 0.055;
            float2 i0 = floor(q), f = frac(q);
            f = f * f * (3.0 - 2.0 * f);
            float a = frac(sin(dot(i0, float2(127.1, 311.7))) * 43758.5453);
            float b = frac(sin(dot(i0 + float2(1, 0), float2(127.1, 311.7))) * 43758.5453);
            float c = frac(sin(dot(i0 + float2(0, 1), float2(127.1, 311.7))) * 43758.5453);
            float d = frac(sin(dot(i0 + float2(1, 1), float2(127.1, 311.7))) * 43758.5453);
            o.dry = lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed3 tip = lerp(_TipColor.rgb, _DryColor.rgb, smoothstep(0.45, 0.85, IN.dry) * (0.6 + 0.4 * IN.tint));
            tip = lerp(tip, _TipColor.rgb * fixed3(0.8, 1.05, 0.8), smoothstep(0.3, 0.05, IN.dry));
            fixed3 c = lerp(_BaseColor.rgb, tip, IN.bladeHeight);
            c *= 0.82 + 0.36 * IN.tint;
            o.Albedo = c;
            o.Emission = c * 0.10 * IN.bladeHeight;   // light coming through the blade
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack Off
}
