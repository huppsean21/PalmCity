// Photographed sky (Poly Haven CC0 HDRIs) for the built-in pipeline. Blends day, dusk, night and overcast
// panoramas by time of day and weather, turns each so its sun sits where the game's sun is, and flashes for lightning.
// On top of that sits a cloud dome: a baked 2048 px Perlin-Worley texture (Tools/bake_cloud_dome.py, no photos) projected onto a
// flattened sky plane, scrolled slowly by the game clock, lit from the sun side with silver rims, tinted per time of day, with a dark
// cloudy bank along the horizon at dusk and a grey sheet in storms. (Puff sprites and the ray-marched slab were both rejected by eye.)
Shader "PalmCity/Sky"
{
    Properties
    {
        _Day ("Day", 2D) = "grey" {}
        _Dusk ("Dusk", 2D) = "grey" {}
        _Night ("Night", 2D) = "black" {}
        _Overcast ("Overcast", 2D) = "grey" {}
        _Exposure ("Exposure", Float) = 1
        _DuskW ("Dusk weight", Range(0, 1)) = 0
        _NightW ("Night weight", Range(0, 1)) = 0
        _Cloud ("Overcast weight", Range(0, 1)) = 0
        _Flash ("Lightning", Float) = 0
        _SunAng ("Sun angle (radians, atan2(z, x))", Float) = 0
        _Offsets ("Sun angle in each panorama", Vector) = (0, 0, 0, 0)
        _Scales ("Brightness of each panorama", Vector) = (1, 1, 1, 1)
        _Tint ("Smog tint", Color) = (1, 1, 1, 1)
        _HorizonHaze ("Haze colour near the horizon", Color) = (0.8, 0.76, 0.66, 1)
        _HazeAmount ("Haze amount", Range(0, 1)) = 0.35
        _CloudTex ("Cloud dome (R cumulus, G billow, B wisps, A macroC)", 2D) = "black" {}
        _DomeOn ("Cloud dome on", Range(0, 1)) = 0
        _DomeCover ("Cloud cover", Range(0, 1)) = 0.38
        _DomeDark ("Cloud darkness (storm)", Range(0, 1)) = 0
        _DomeHour ("Game hour (scrolls the dome)", Float) = 13
        _DomeSun ("Direction to the sun", Vector) = (0, 1, 0, 0)
        _DomeUV0 ("Dome offset (art direction)", Vector) = (0.82, 0.45, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Day, _Dusk, _Night, _Overcast, _CloudTex;
            float _Exposure, _DuskW, _NightW, _Cloud, _Flash, _SunAng, _HazeAmount;
            float _DomeOn, _DomeCover, _DomeDark, _DomeHour;
            float4 _DomeSun, _DomeUV0;
            float4 _Offsets, _Scales;
            half4 _Tint, _HorizonHaze;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half3 Pano (sampler2D tex, float3 d, float offset)
            {
                float ang = atan2(d.z, d.x) - _SunAng + offset;
                float2 uv = float2(0.5 - ang / (2.0 * UNITY_PI), 0.5 + asin(clamp(d.y, -1.0, 1.0)) / UNITY_PI);
                uv.x = frac(uv.x);
                return tex2Dlod(tex, float4(uv, 0, 0)).rgb;
            }


            // The cloud dome. Same maths as the offline mock in Tools/sky_mock (tuned there before any Unity run).
            half3 DomeClouds (float3 d, half3 baseSky)
            {
                float up = max(d.y, 0.0);
                float2 p = d.xz / (up + 0.16);                                  // flattened sky plane: clouds pile up toward the horizon
                float2 wind = _DomeHour * float2(0.25, 0.083333) + _DomeUV0.xy;   // 24 h = 6 x 2 tiles: midnight wraps seamlessly
                float2 sxz = _DomeSun.xz / max(length(_DomeSun.xz), 1e-4);
                float cover = _DomeCover, dark = _DomeDark, duskW = _DuskW, nightW = _NightW, day = 1.0 - nightW;
                float2 uv = p * 0.20 + wind;
                float macroC = tex2D(_CloudTex, p * 0.10 + 0.3 + wind * 0.5).a;
                float band = 1.0 - smoothstep(0.04, 0.50, up);
                float cov = saturate(cover + 0.22 * duskW + 0.40 * duskW * band + 0.2 * dark * band);
                float mshape = 0.55 + 0.9 * macroC;
                float4 tA = tex2D(_CloudTex, uv);
                float dens = tA.r * mshape - (1.0 - tex2D(_CloudTex, uv * 2.0).g) * 0.16;
                float thr = 1.0 - 0.94 * cov;
                float soft = saturate(dark + (cover - 0.6) * 1.2);
                float alpha = smoothstep(thr, thr + lerp(0.004, 0.30, soft), dens);   // fair-weather rims are a hard cut; storms soften
                float baseD = tA.r * mshape;
                float dS = tex2D(_CloudTex, uv + sxz * 0.028).r * mshape;
                float toward = saturate(0.55 - (dS - baseD) * 13.0);               // thickness toward the sun = shade, soft lobes (sharper than the first dome: clouds read as lumps, not cut-outs)
                float az = dot(d.xz, sxz);
                float sunSide = smoothstep(-0.2, 0.8, az);
                toward *= lerp(1.0, 0.15 + 0.85 * smoothstep(-0.1, 0.9, az), duskW);   // at dusk only the sun side of the bank is lit
                float core = saturate((dens - thr) / 0.55);
                float w = lerp(0.075, 0.30, saturate(dark + (cover - 0.6) * 1.2));
                half3 litC = lerp(half3(1.0, 0.97, 0.92), half3(0.50, 0.24, 0.14), duskW * (1.0 - 0.8 * dark)) * (1.0 - dark * 0.25) * day + half3(0.05, 0.06, 0.10) * nightW;
                // darker blue-grey undersides in fair weather; a storm sheet is a mid-dark grey, never black (ticket 213: the whole storm sky rendered 0-15 / 255)
                half3 shadeDay = lerp(half3(0.20, 0.24, 0.33), half3(0.46, 0.48, 0.52), dark);   // fair-weather bellies a step darker: more light-and-dark structure (SA cumulus)
                half3 shadeC = lerp(shadeDay, half3(0.045, 0.040, 0.075), duskW * (1.0 - 0.8 * dark)) * (1.0 - dark * 0.25) * day + half3(0.03, 0.035, 0.06) * nightW;
                shadeC = lerp(shadeC, _HorizonHaze.rgb * 0.90, duskW * sunSide * (1.0 - nightW) * 0.60);   // sun-side bank next to the shaft is haze-coloured, not a black cut-out; the away side stays dark
                half3 rimC = lerp(half3(0.55, 0.52, 0.45), half3(0.85, 0.42, 0.16), duskW) * day;   // a bright silver lining on the sun side
                half3 col = lerp(shadeC, litC, toward * (1.0 - 0.85 * core)) * (1.0 - lerp(0.46, 0.18, dark) * core) * (0.86 + 0.28 * tex2D(_CloudTex, uv * 2.0).g);
                // flat dark bottoms: the thick middle of a cloud seen from below, strongest where it is low in the sky
                col *= 1.0 - 0.30 * (1.0 - dark) * core * smoothstep(0.85, 0.15, up) * (1.0 - 0.85 * duskW * sunSide);   // the flat dark underside was the hard vertical edge against the towers on the sun side
                float rimK = (1.0 - saturate((dens - thr) / (w * 1.1 + 0.012))) * smoothstep(-0.3, 0.8, az);   // narrow, crisp rim
                col += rimC * (rimK * toward);
                float glow = duskW * (1.0 - core) * band * smoothstep(0.0, 1.0, az);   // dusk: the underside of the bank burns orange toward the sun
                col += half3(1.0, 0.45, 0.16) * (1.1 * glow * alpha);
                float wi = tex2D(_CloudTex, p * float2(0.10, 0.34) + wind * 2.0).b * tex2D(_CloudTex, p * 0.07 + 0.3).a;   // thin high wisps
                float wal = smoothstep(0.50, 0.95, wi) * 0.35 * (1.0 - nightW) * (1.0 - dark) * smoothstep(0.25, 0.7, up);
                // low clouds are seen through the smog: toward the horizon the cloud colour goes to the haze colour (thick brown distance, and no black storm wall)
                float hazeK = (1.0 - smoothstep(0.0, 0.50, up)) * 0.68 * (1.0 - duskW) * (1.0 - nightW);   // walls27: sky beside far fogged towers read +0.18 (rain) darker than them; the haze reaches the height those towers' tops do (~25 deg)
                // dusk: the dark bank thins into the warm horizon glow instead of ending in a hard dark shape against the fogged towers (walls8: a dark tower-shaped blob between
                // the far towers). Only the lowest ~10 degrees melt; the bank overhead stays dark.
                hazeK += (1.0 - smoothstep(0.02, lerp(0.24, 0.55, sunSide), up)) * lerp(0.70, 0.95, sunSide) * duskW * (1.0 - nightW);   // sun-side only: melt the bank at tower-top height into the glow; away side unchanged (dark-dusk bar)
                hazeK = saturate(hazeK);
                col = lerp(col, _HorizonHaze.rgb * 0.85, hazeK);
                float fade = smoothstep(0.015, lerp(0.16, 0.40, sunSide * duskW), up);   // sun-side clouds thin up to the tower tops; away-from-sun fade stays at 0.16
                alpha *= fade * (1.0 - 0.45 * nightW);
                half3 o = baseSky * (1.0 - alpha) + col * alpha;
                o = o * (1.0 - wal) + litC * (0.9 * wal);
                return lerp(baseSky, o, _DomeOn);
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 up = float3(d.x, max(d.y, 0.002), d.z);   // below the horizon, repeat the horizon colour
                up = normalize(up);
                half3 day = min(Pano(_Day, up, _Offsets.x) * _Scales.x, 12.0);
                half3 dusk = min(Pano(_Dusk, up, _Offsets.y) * _Scales.y, 12.0);
                half3 night = Pano(_Night, up, _Offsets.z) * _Scales.z;
                half3 over = Pano(_Overcast, up, _Offsets.w) * _Scales.w;
                half3 c = lerp(day, dusk, _DuskW);
                c = lerp(c, over * lerp(1.0, 0.35, _DuskW * (1.0 - 0.8 * _DomeDark)), _Cloud);   // walls28: a storm dusk is a dusky grey sheet, not the clear-dusk dark bank (stormy dusk rendered a black hole)
                c = lerp(c, night * lerp(1.0, 0.6, _Cloud), _NightW);
                c *= _Tint.rgb;
                // a clear day sky is a deep blue (San Andreas), not a grey-blue: the photo panorama is washed out, so push its saturation up in fair weather.
                // This also separates cloud from sky for the cloud-edge checks. Not at dusk, night or under cloud (the overcast and dusk looks are tuned).
                half skyL = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = max(half3(0, 0, 0), lerp(half3(skyL, skyL, skyL), c, 1.0 + 0.55 * (1.0 - _Cloud) * (1.0 - _DuskW) * (1.0 - _NightW)));
                // dusk: away from the sun the clear gaps go dark teal, not peach (the benchmark dusk is a dark cloudy sky)
                float2 sxz = _DomeSun.xz / max(length(_DomeSun.xz), 1e-4);
                float farSide = 1.0 - saturate(dot(up.xz, sxz) * 0.5 + 0.5);
                c *= 1.0 - _DomeOn * _DuskW * 0.9 * (farSide * (0.55 + 0.45 * up.y));
                c *= 1.0 - _DomeOn * 0.30 * _DuskW * up.y;
                c *= lerp(half3(1, 1, 1), half3(0.50, 0.70, 0.95), _DuskW * farSide * _DomeOn);
                // dusk gaps between the clouds are a real sunset gradient, not a flat grey-blue: deep indigo overhead, dusty violet, then peach-orange at the horizon, brighter on the sun side (SA dusk)
                {
                    float dz = _DuskW * _DomeOn * (1.0 - _NightW) * (1.0 - _Cloud);
                    half3 grad = lerp(half3(0.80, 0.42, 0.26), half3(0.30, 0.22, 0.32), smoothstep(0.0, 0.20, up.y));
                    grad = lerp(grad, half3(0.06, 0.11, 0.26), smoothstep(0.16, 0.70, up.y));
                    grad *= lerp(0.55, 1.0, 1.0 - farSide);
                    c = lerp(c, grad, dz * 0.65);
                }
                // smog: the low sky fades into the haze colour, like San Andreas' brown distance
                float h = saturate(1.0 - up.y * 3.0);
                // Low sunlight scatters toward the observer on the sunward horizon;
                // the opposite bank remains in the earth's shadow.
                float sunward = smoothstep(0.08, 0.55, 1.0 - farSide);
                float duskAir = _DuskW * (1.0 - _NightW) * sunward;
                c = lerp(c, _HorizonHaze.rgb, h * h * _HazeAmount * (1.0 - duskAir));
                c = DomeClouds(up, c);
                // At sunset the same low layer of smog sits in front of both the panorama
                // and the cloud bank. Its path length increases toward the horizon.
                float airPath = _HazeAmount * 0.24 / max(up.y, 0.035);
                float airBlend = duskAir * (1.0 - exp(-airPath)) * (1.0 - smoothstep(0.20, 0.65, up.y));
                c = lerp(c, _HorizonHaze.rgb / max(_Exposure, 0.001), airBlend);
                c += _Flash * half3(0.75, 0.8, 1.0) * (0.4 + 0.6 * saturate(up.y * 2.0));
                return half4(c * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
