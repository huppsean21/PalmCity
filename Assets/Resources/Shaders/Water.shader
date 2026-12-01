// The sea: a flat sheet whose surface is rippled by several overlapping wave trains, so
// reflections of the sky and sun break up and move.
Shader "PalmCity/Water"
{
    Properties
    {
        _Color ("Colour", Color) = (0.04, 0.22, 0.30, 1)
        _Smooth ("Smoothness", Range(0, 1)) = 0.94
        _SeaTop ("Sea level: hidden while the camera is under it", Float) = -2.0
        _ClipBelow ("Hide faces below (the block's bottom, seen by swimmers)", Float) = -2.25
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _Color;
        half _Smooth;
        float _ClipBelow, _SeaTop;

        struct Input
        {
            float3 worldPos;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // only the top sheet is the sea; the underside is drawn by WaterUnder
            clip(IN.worldPos.y - _ClipBelow);
            // a swimmer under the surface sees WaterUnder instead (the block's faces drew dark ripples overhead)
            clip(_WorldSpaceCameraPos.y - _SeaTop);
            float2 p = IN.worldPos.xz;
            float t = _Time.y;

            float2 slope = float2(0.0, 0.0);
            slope += float2(0.80, 0.60) * cos(dot(p, float2(0.80, 0.60)) * 0.35 + t * 1.1) * 0.10;
            slope += float2(-0.50, 0.86) * cos(dot(p, float2(-0.50, 0.86)) * 0.90 + t * 1.7) * 0.07;
            slope += float2(0.30, -0.95) * cos(dot(p, float2(0.30, -0.95)) * 2.30 + t * 2.6) * 0.05;
            slope += float2(-0.90, -0.40) * cos(dot(p, float2(-0.90, -0.40)) * 5.10 + t * 3.4) * 0.03;

            // ripples fade with distance so the horizon doesn't sparkle
            float fade = saturate(1.0 - distance(IN.worldPos, _WorldSpaceCameraPos) / 900.0);
            slope *= 0.25 + 0.75 * fade;

            o.Normal = normalize(float3(-slope.x, -slope.y, 1.0));
            o.Albedo = _Color.rgb;
            o.Metallic = 0.1;
            o.Smoothness = _Smooth;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
