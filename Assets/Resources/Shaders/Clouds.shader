// Volumetric cumulus over the city: each pixel of a high sheet marches a ray through a 380-720 m slab of
// noise-built cloud, with Beer-Lambert absorption, a short march toward the sun for self-shadowing
// (dark bellies, bright tops), a forward-scatter silver lining and powder darkening at the edges.
Shader "PalmCity/Clouds"
{
    Properties
    {
        _MainTex ("Noise", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Cover ("Clear sky amount", Range(0, 1)) = 0.52
        _Thickness ("Slab thickness (m)", Float) = 340
        _Density ("Density", Float) = 0.022
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Cover, _Thickness, _Density;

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

            static const float Base = 380.0;

            // cloud density at a point: coverage from the fBm (R) with a sharp threshold, a rounded height profile,
            // and cellular billows (G) eating into the edges so the outline is crisp cauliflower, not a smeared blob
            float Density (float3 p)
            {
                float h = saturate((p.y - Base) / _Thickness);
                float2 wind = _Time.y * float2(2.2, 0.9);
                float2 q = (p.xz + wind) * 0.00028;
                // the large fBm iso-lines were still tracing long silky ribbons (ticket 106, edge 0.60 of 0.8). Warp the
                // shape sample by mid-frequency billows so the contour itself is lumpy domes, not a smooth wave
                float2 warp = tex2Dlod(_MainTex, float4(q * 3.4 + 0.19, 0, 0)).gb - 0.5;
                float shape = tex2Dlod(_MainTex, float4(q + warp * 0.14, 0, 0)).r;
                // tighter coverage: only the peaks become cloud, so mid-density sheets do not smear into ribbons at a slant
                float cover = saturate((shape - _Cover * 0.9) * 6.0);
                float d = saturate((cover - h * 1.05) * 28.0) * saturate(h * 14.0);
                if (d <= 0.04) return 0.0;
                float2 dq = (p.xz + wind * 1.6) * 0.0021 + p.y * 0.0013;
                float billow = tex2Dlod(_MainTex, float4(dq, 0, 0)).g * 0.4 + tex2Dlod(_MainTex, float4(dq * 3.1 + 0.37, 0, 0)).g * 0.35
                    + tex2Dlod(_MainTex, float4(dq * 9.7 + 0.71, 0, 0)).g * 0.25;
                // stronger bite on the outline
                d = saturate((d - (1.0 - billow) * (0.85 + 0.25 * h)) / max(1e-3, 1.0 - (1.0 - billow) * 0.85));
                // drop the thin spray fringe (it was softening the edge score) and harden the remaining margin
                if (d <= 0.05) return 0.0;
                return smoothstep(0.0, 0.02, d);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 cam = _WorldSpaceCameraPos;
                float3 dir = normalize(i.worldPos - cam);
                if (dir.y <= 0.01 && cam.y < Base) return 0;

                // the stretch of the view ray inside the slab
                float tIn = (Base - cam.y) / dir.y, tOut = (Base + _Thickness - cam.y) / dir.y;
                if (cam.y > Base && cam.y < Base + _Thickness) tIn = 0;
                if (tIn > tOut) { float t = tIn; tIn = tOut; tOut = t; }
                tIn = max(tIn, 0);
                float away = tIn * length(dir.xz);
                if (away > 9000.0) return 0;
                float span = min(tOut - tIn, 1500.0);

                float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
                float sunUp = saturate(sunDir.y * 4.0 + 0.15);
                float cosA = dot(dir, sunDir);
                // Henyey-Greenstein forward lobe plus a little back-scatter
                float g = 0.55;
                float hg = (1 - g * g) / pow(1 + g * g - 2 * g * cosA, 1.5) * 0.0796;
                float phase = 0.7 + hg * 2.2;

                const int STEPS = 128;
                span = min(span, 800.0);   // long grazing rays get the same step count over less distance: fewer, finer bands
                float stepLen = span / STEPS;
                // per-pixel white-noise offset: the interleaved-gradient pattern lined up into a visible diagonal hatching (like a
                // fingerprint) on the cloud faces seen at a slant; unstructured grain does not read as a pattern
                float jitter = frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453);
                float trans = 1.0;
                float3 light = 0;
                float3 sunCol = _Color.rgb * (0.45 + 0.75 * _LightColor0.rgb);
                float3 ambTop = lerp(unity_AmbientSky.rgb * 1.6, _Color.rgb * 0.95, 0.5);
                float3 ambBot = (unity_AmbientGround.rgb * 0.5 + unity_FogColor.rgb * 0.3) * 0.8;
                [loop] for (int s = 0; s < STEPS; s++)
                {
                    float3 p = cam + dir * (tIn + (s + jitter) * stepLen);
                    float d = Density(p);
                    if (d > 0.002)
                    {
                        // light reaching this point: a short march toward the sun
                        float shadow = 0;
                        [unroll] for (int k = 1; k <= 4; k++)
                            shadow += Density(p + sunDir * (k * k * 14.0)) * (k * 1.0);
                        float toSun = exp(-shadow * _Density * 95.0);
                        float powder = 1.0 - exp(-d * 9.0);
                        float h = saturate((p.y - Base) / _Thickness);
                        float3 amb = lerp(ambBot, ambTop, h);
                        float3 c = sunCol * toSun * phase * powder * sunUp * 1.45 + amb * lerp(0.35, 0.7, h);
                        float ext = d * _Density * stepLen;
                        float a = 1.0 - exp(-ext);
                        light += trans * a * c;
                        trans *= 1.0 - a;
                        if (trans < 0.02) break;
                    }
                }
                float alpha = (1.0 - trans) * _Color.a;
                // melt into the haze far away
                float fade = saturate(1.0 - away / 9000.0);
                float3 col = light / max(1.0 - trans, 1e-3);
                col = lerp(unity_FogColor.rgb, col, saturate(fade * 1.4));
                return fixed4(col, alpha * fade);
            }
            ENDCG
        }
    }
    Fallback Off
}
