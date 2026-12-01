// The sea: many wave trains at irrational angles plus two scales of drifting gradient noise, each band faded out
// by its own screen-space footprint (so distant water never shows stripes or moire), large-scale colour patches,
// sparse whitecaps near the camera, and roughness that rises with distance so the sun glints break up into a glare
// path instead of a repeating sparkle.
Shader "PalmCity/Water"
{
    Properties
    {
        _Color ("Colour", Color) = (0.04, 0.22, 0.30, 1)
        _Deep ("Deep colour", Color) = (0.02, 0.12, 0.20, 1)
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

        fixed4 _Color, _Deep;
        half _Smooth;
        sampler2D _PcShoreTex;
        float4 _PcShoreRect;   // x0, z0, 1/size, max metres

        static const float2 dirs[8] = { float2(0.80, 0.60), float2(-0.47, 0.88), float2(0.29, -0.96), float2(-0.93, -0.37),
                                        float2(0.62, -0.78), float2(-0.13, 0.99), float2(0.97, 0.24), float2(-0.71, -0.70) };
        static const float freqs[8] = { 0.21, 0.37, 0.61, 0.97, 1.53, 2.41, 3.83, 6.07 };
        // slope weights: long swells are gentle (steep long waves read as bands across the whole sea at a grazing view)
        static const float amps[8]  = { 0.018, 0.024, 0.03, 0.034, 0.034, 0.03, 0.024, 0.018 };
        float _ClipBelow, _SeaTop;

        struct Input
        {
            float3 worldPos;
        };

        float2 hash2(float2 p)
        {
            p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
            return -1.0 + 2.0 * frac(sin(p) * 43758.5453);
        }

        // gradient noise with its analytic derivative (xy = d/dp, z = value)
        float3 gnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
            float2 ga = hash2(i), gb = hash2(i + float2(1, 0)), gc = hash2(i + float2(0, 1)), gd = hash2(i + float2(1, 1));
            float va = dot(ga, f), vb = dot(gb, f - float2(1, 0)), vc = dot(gc, f - float2(0, 1)), vd = dot(gd, f - float2(1, 1));
            float v = va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * (va - vb - vc + vd);
            float2 d = ga + u.x * (gb - ga) + u.y * (gc - ga) + u.x * u.y * (ga - gb - gc + gd)
                     + du * (u.yx * (va - vb - vc + vd) + float2(vb, vc) - va);
            return float3(d, v);
        }

        // how much of a wave of this frequency survives at this pixel's footprint (kills aliasing band by band)
        float keep(float freq, float footprint) { return saturate(1.0 - freq * footprint * 0.9); }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // only the top sheet is the sea; the underside is drawn by WaterUnder
            clip(IN.worldPos.y - _ClipBelow);
            // a swimmer under the surface sees WaterUnder instead (the block's faces drew dark ripples overhead)
            clip(_WorldSpaceCameraPos.y - _SeaTop);
            float2 p = IN.worldPos.xz;
            float t = _Time.y;
            float footprint = max(length(ddx(p)), length(ddy(p)));   // metres per pixel here
            float dist = distance(IN.worldPos, _WorldSpaceCameraPos);

            // swell: eight wave trains, directions and lengths chosen not to line up (no regular cross-hatch)
            float2 slope = 0;
            // domain warp: bends every crest line by up to ~20 m so no wave train stays straight across the view
            float2 warp = float2(gnoise(p * 0.017 + 11.3).z, gnoise(p * 0.017 - 4.7).z) * 22.0;
            float2 pw = p + warp;
            [unroll] for (int k = 0; k < 8; k++)
            {
                float f = freqs[k];
                float w = amps[k] * keep(f / 6.2832, footprint);
                slope += dirs[k] * cos(dot(pw, dirs[k]) * f + t * sqrt(9.8 * f) * 0.55 + k * 1.7) * w;
            }
            // choppy detail: two scales of drifting noise, also faded by footprint
            float3 n1 = gnoise(p * 0.18 + float2(t * 0.03, t * 0.02));
            float3 n2 = gnoise(p * 0.73 - float2(t * 0.05, -t * 0.04));
            float3 n3 = gnoise(p * 2.9 + float2(t * 0.11, t * 0.07));
            slope += n1.xy * 0.18 * 0.24 * keep(0.18, footprint);
            slope += n2.xy * 0.73 * 0.08 * keep(0.73, footprint);
            slope += n3.xy * 2.9 * 0.018 * keep(2.9, footprint);

            o.Normal = normalize(float3(-slope.x, -slope.y, 1.0));

            // colour: big slow patches of deeper and lighter water (wind shadows, depth), so the sea is not one flat tint
            float patch = gnoise(p * 0.004 + 3.1).z * 0.5 + gnoise(p * 0.015 - 7.3).z * 0.35;
            float3 col = lerp(_Deep.rgb, _Color.rgb, saturate(0.55 + patch));

            // whitecaps: only on the steepest crests, sparse, close to the camera
            float crest = saturate((n2.z + n1.z * 0.6) * 1.6 - 0.95) * keep(0.73, footprint) * saturate(1.0 - dist / 260.0);
            col = lerp(col, float3(0.86, 0.90, 0.90), crest * 0.55);

            // shallows and surf: distance to the nearest land, baked once for the whole map
            float shore = tex2D(_PcShoreTex, (p - _PcShoreRect.xy) * _PcShoreRect.z).r * _PcShoreRect.w;
            float shallow = saturate(1.0 - shore / 45.0);
            col = lerp(col, float3(0.10, 0.42, 0.42), shallow * shallow * 0.75);
            // bands of surf roll toward the shore, broken up by the chop so they never read as clean stripes
            float brk = n1.z * 2.2 + gnoise(p * 0.05 + t * 0.02).z * 3.0;
            float band = saturate(sin(shore * 0.55 - t * 1.4 + brk) * 2.0 - 1.1) * saturate(1.0 - shore / 22.0);
            float edge = saturate(1.0 - shore / 3.5);
            float foam = saturate(max(band * (0.55 + 0.45 * n2.z), edge * (0.7 + 0.3 * n3.z))) * saturate(1.0 - dist / 900.0);
            col = lerp(col, float3(0.90, 0.93, 0.92), foam * 0.85);
            crest = max(crest, foam);

            // sky mirror: a Fresnel reflection of the environment, strong at grazing angles like real open water
            float3 N = normalize(float3(-slope.x, 1.0, -slope.y));
            float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float fres = 0.02 + 0.98 * pow(1.0 - saturate(dot(N, V)), 5.0);
            half4 env = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflect(-V, N), 1.5 + saturate(footprint / 2.0) * 2.0);
            float3 sky = DecodeHDR(env, unity_SpecCube0_HDR);
            o.Emission = sky * fres * 0.55 * (1.0 - foam);
            col *= 1.0 - fres * 0.7 * (1.0 - foam);

            // sun glitter: a tight, sparkling highlight off the sharpest ripple facets, a glare path toward the sun
            float3 L = normalize(_WorldSpaceLightPos0.xyz);
            float3 sn = normalize(float3(-(slope.x + n3.x * 0.05), 1.0, -(slope.y + n3.y * 0.05)));
            float glint = pow(saturate(dot(sn, normalize(L + V))), 700.0) * 18.0 * saturate(L.y * 5.0 + 0.2) * (1.0 - foam);
            o.Emission += min(glint, 6.0) * _LightColor0.rgb;

            o.Albedo = col;
            o.Metallic = 0.04;
            // rougher far away: the filtered-out ripples still scatter the sun, as a soft glare path rather than stripes
            o.Smoothness = lerp(_Smooth, _Smooth - 0.18, saturate(footprint / 2.5)) - crest * 0.4;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
