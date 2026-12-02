// Blades of grass: drawn in huge numbers with GPU instancing, swaying in the wind,
// darker at the root and lighter at the tip.
Shader "PalmCity/Grass"
{
    Properties
    {
        _BaseColor ("Root colour", Color) = (0.07, 0.16, 0.05, 1)
        _TipColor ("Tip colour", Color) = (0.38, 0.415, 0.15, 1)
        _DryColor ("Dry patch colour", Color) = (0.62, 0.53, 0.31, 1)
        _LushColor ("Lush patch tip colour", Color) = (0.03, 0.52, 0.05, 1)
        _SoilColor ("Worn earth patch colour", Color) = (0.36, 0.27, 0.15, 1)
        _BleachColor ("Sun-bleached yellow-green patch tip colour", Color) = (0.44, 0.50, 0.19, 1)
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
        fixed4 _LushColor;
        fixed4 _SoilColor;
        fixed4 _BleachColor;
        float _Wind;

        struct Input
        {
            float bladeHeight;
            float tint;
            float dry;
            float lush;
            float soil;
            float mid;
            float clump;
        };

        float vnoise (float2 q)
        {
            float2 i0 = floor(q), f = frac(q);
            f = f * f * (3.0 - 2.0 * f);
            float a = frac(sin(dot(i0, float2(127.1, 311.7))) * 43758.5453);
            float b = frac(sin(dot(i0 + float2(1, 0), float2(127.1, 311.7))) * 43758.5453);
            float c = frac(sin(dot(i0 + float2(0, 1), float2(127.1, 311.7))) * 43758.5453);
            float d = frac(sin(dot(i0 + float2(1, 1), float2(127.1, 311.7))) * 43758.5453);
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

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
            // two more scales of the same ground-space noise: lush deep-green and yellow-olive patches a few metres across, and bare earth patches
            o.lush = vnoise(worldPos.xz * 0.30 + 17.3) * 0.6 + vnoise(worldPos.xz * 0.85 + 3.1) * 0.4;   // patches 1.2-3.5 m: a lawn view crosses dozens (at 7 m the whole probe view sat in one patch, std 0.012)
            o.mid = vnoise(worldPos.xz * 0.19 + 31.4) * 0.6 + vnoise(worldPos.xz * 0.57 + 7.7) * 0.4;
            o.clump = vnoise(worldPos.xz * 2.1 + 71.0) * 0.65 + vnoise(worldPos.xz * 5.3 + 12.0) * 0.35;   // tufts 20-50 cm across: lighter and darker olive-green clumps
            o.soil = vnoise(worldPos.xz * 0.085 + 53.7) * 0.7 + vnoise(worldPos.xz * 0.30 + 9.9) * 0.3;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            // SA lawns are dusty olive green with dry tan patches, never neon (walls8 lush 0.72 was lime): a lawn is patchy: deep lush green, ordinary green and sun-bleached yellow-green in patches 4-12 m across (ticket 219 lawn: one even green, std 0.012)
            float lushW = smoothstep(0.44, 0.54, IN.lush);
            float bleachW = smoothstep(0.42, 0.56, IN.mid) * (1.0 - lushW);
            fixed3 tip = lerp(_TipColor.rgb, _LushColor.rgb, lushW);
            tip = lerp(tip, _BleachColor.rgb, bleachW);
            tip = lerp(tip, _DryColor.rgb, smoothstep(0.62, 0.90, IN.dry) * (0.6 + 0.4 * IN.tint));
            tip = lerp(tip, _TipColor.rgb * fixed3(0.8, 1.05, 0.8), smoothstep(0.3, 0.05, IN.dry) * 0.5);
            float soilW = smoothstep(0.60, 0.74, IN.soil);
            tip = lerp(tip, _SoilColor.rgb * (0.85 + 0.3 * IN.tint), soilW * 0.75);
            // the dense root layer is most of what a lawn view sees, so the patches colour it too (a constant dark-green root hid every patch in tickets 219-221)
            fixed3 baseC = lerp(_BaseColor.rgb, fixed3(0.02, 0.22, 0.03), lushW);
            baseC = lerp(baseC, fixed3(0.24, 0.27, 0.09), bleachW);
            baseC = lerp(baseC, _SoilColor.rgb * 0.55, soilW * 0.6);
            fixed3 c = lerp(baseC, tip, saturate(0.3 + 0.7 * IN.bladeHeight));
            c *= 0.82 + 0.36 * IN.tint;
            // clumps: value and a little yellow-olive vs blue-green across tufts, so a lawn varies in green value everywhere (SA lawns do), not only in big patches; no stripes
            float cl = smoothstep(0.25, 0.75, IN.clump);
            c *= lerp(0.74, 1.26, cl);
            c *= lerp(fixed3(0.86, 1.0, 1.06), fixed3(1.14, 1.0, 0.86), cl);
            o.Albedo = c;
            o.Emission = c * 0.10 * IN.bladeHeight;   // light coming through the blade
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack Off
}
