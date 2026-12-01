// Finishing pass for the whole picture: glow around bright things, film-style tone
// mapping so highlights roll off instead of clipping, a little extra colour and contrast,
// and darker corners.
Shader "Hidden/PalmCity/PostFX"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold, _Intensity, _Exposure, _Saturation, _Contrast, _Vignette;
    sampler2D_float _CameraDepthTexture;
    sampler2D _AoTex;
    float4 _ProjInfo;      // x = 1 / projection[0][0], y = 1 / projection[1][1]
    float _AoRadius, _AoStrength, _AoOn, _Sharpen, _Grain;
    float4 _MoodGain, _MoodLift;
    float4 _WetSSR;        // x = strength (wetness), y = camera height above the street, z = time
    float4 _UpView;        // world up in the ViewPos frame (x right, y up, z forward)   // time-of-day and weather grade: gain (rgb, w = exposure), lift (rgb, w = saturation)
    sampler2D _LutTex;
    float _Grade, _HeatHaze, _GodRays, _LensDrops;
    float4 _Sun;           // xy = sun on screen (0-1), z = strength, w = aspect
    static const float ghostAt[4] = { 0.55, 1.1, 1.45, 1.9 };
    static const float ghostSize[4] = { 0.05, 0.09, 0.035, 0.14 };
    static const float3 ghostTint[4] = { float3(0.6, 0.8, 1.0), float3(1.0, 0.7, 0.4), float3(0.6, 1.0, 0.7), float3(0.8, 0.6, 1.0) };

    // sun glare and lens flare: a soft halo, a faint horizontal streak, and tinted ghosts mirrored through the centre,
    // all scaled by how much of the sun disc the depth buffer shows (towers and trees block it)
    half3 SunFlare (float2 uv, float2 depthUv)
    {
        if (_Sun.z <= 0.001) return 0;
        float2 sp = _Sun.xy;
        float vis = 0.0;
        [unroll] for (int k = 0; k < 5; k++)
        {
            float2 o = float2(k == 1 ? 0.006 : k == 2 ? -0.006 : 0.0, k == 3 ? 0.008 : k == 4 ? -0.008 : 0.0);
            float2 du = saturate(sp + o);
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0.0) du.y = 1.0 - du.y;
            #endif
            vis += step(0.999, Linear01Depth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(du, 0, 0)))) * 0.2;
        }
        float s = _Sun.z * vis;
        if (s <= 0.001) return 0;
        float2 d = (uv - sp) * float2(_Sun.w, 1.0);
        float r = length(d);
        half3 col = half3(1.0, 0.86, 0.62) * (exp(-r * 9.0) * 0.55 + exp(-r * 2.6) * 0.12);   // glare
        col += half3(1.0, 0.8, 0.55) * exp(-abs(d.y) * 260.0) * exp(-abs(d.x) * 3.0) * 0.18;   // streak
        float2 axis = 0.5 - sp;
        [unroll] for (int g = 0; g < 4; g++)
        {
            float2 gp = sp + axis * ghostAt[g];
            float gr = length((uv - gp) * float2(_Sun.w, 1.0));
            col += ghostTint[g] * smoothstep(ghostSize[g], ghostSize[g] * 0.6, gr) * 0.05;
        }
        return col * s;
    }

    // crepuscular rays: march from this pixel toward the sun on screen and add up the open sky it passes over;
    // towers and trees in the way (near depth) block the march, so light shafts fall between the buildings
    half3 GodRays (float2 uv, float2 depthUv, float dither)
    {
        if (_Sun.z <= 0.001) return 0;
        float2 sp = _Sun.xy;
        float2 delta = (sp - uv) * (1.0 / 20.0);
        float2 p = uv + delta * dither;
        float acc = 0.0, w = 1.0;
        [loop] for (int k = 0; k < 20; k++)
        {
            float2 q = p;
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0.0) q.y = 1.0 - q.y;
            #endif
            float open = step(0.999, Linear01Depth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(q, 0, 0))));
            acc += open * w;
            w *= 0.955;
            p += delta;
        }
        float fall = saturate(1.2 - length((uv - sp) * float2(_Sun.w, 1.0)) * 1.1);   // fades with distance from the sun
        return half3(1.0, 0.78, 0.5) * (acc / 20.0) * fall * fall * _Sun.z * _GodRays;
    }

    // 32 x 32 x 32 colour lookup stored as a 1024 x 32 strip: blue picks the tile, red and green the texel
    half3 ApplyLut (half3 c)
    {
        c = saturate(c) * 31.0;
        float b0 = floor(c.b), b1 = min(b0 + 1.0, 31.0);
        float2 uv = float2((c.r + 0.5) / 1024.0, (c.g + 0.5) / 32.0);
        // explicit level: neighbouring pixels jump around the strip, so normal (anisotropic) sampling would smear tiles
        half3 a = tex2Dlod(_LutTex, float4(uv + float2(b0 / 32.0, 0), 0, 0)).rgb;
        half3 b = tex2Dlod(_LutTex, float4(uv + float2(b1 / 32.0, 0), 0, 0)).rgb;
        return lerp(a, b, c.b - b0);
    }

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert (appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    half3 Box (float2 uv, float delta)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-delta, -delta, delta, delta);
        half3 s = tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb
                + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb;
        return s * 0.25;
    }

    half4 fragPrefilter (v2f i) : SV_Target
    {
        half3 c = Box(i.uv, 1.0);
        // a NaN or infinite pixel (a bad normal, a zero-length vector in some shader) would otherwise flood the
        // whole bloom chain and come out as big white blobs round it: such pixels add no glow
        if (any(isnan(c)) || any(isinf(c)) || any(c < 0.0)) c = half3(0.0, 0.0, 0.0);
        half brightness = max(c.r, max(c.g, c.b));
        half keep = max(0.0, brightness - _Threshold) / max(brightness, 0.0001);
        return half4(min(c * keep, 20.0), 1.0);
    }

    half4 fragDown (v2f i) : SV_Target
    {
        return half4(Box(i.uv, 1.0), 1.0);
    }

    half4 fragUp (v2f i) : SV_Target
    {
        return half4(Box(i.uv, 0.5), 1.0);
    }

    // ---- contact shadows (ambient occlusion): corners, gaps and the ground under things get darker ----

    float2 DepthUv (float2 uv)
    {
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0.0)
            uv.y = 1.0 - uv.y;
        #endif
        return uv;
    }

    // position in front of the camera, in metres, for a point on screen
    // (an explicit level read: the depth texture has no mip levels, and it keeps the sample loop
    // free of gradient instructions, which the compiler warned about)
    float3 ViewPos (float2 uv)
    {
        float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0.0, 0.0)));
        return float3((uv * 2.0 - 1.0) * _ProjInfo.xy * d, d);
    }

    half4 fragAO (v2f i) : SV_Target
    {
        float2 uv = DepthUv(i.uv);
        float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
        if (Linear01Depth(raw) > 0.999)
            return half4(1.0, 1.0, 1.0, 1.0);

        float3 P = ViewPos(uv);
        float3 n = normalize(cross(ddy(P), ddx(P)));
        if (n.z > 0.0) n = -n;                       // the surface faces the camera

        float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
        float2 metre = 1.0 / (2.0 * P.z * _ProjInfo.xy);   // one metre at this distance, in screen units
        float limit = _AoRadius * _AoRadius * 4.0 * 10.0;

        float occ = 0.0;
        for (int k = 0; k < 10; k++)
        {
            float a = (k + noise) * 2.39996;
            float r = sqrt((k + 0.5) / 10.0) * _AoRadius * ((k & 1) == 0 ? 1.0 : 3.2);   // tight contact shadow plus a wide soft one that grounds props
            float3 v = ViewPos(uv + float2(cos(a), sin(a)) * r * metre) - P;
            float vv = dot(v, v);
            occ += max(0.0, dot(v, n) - 0.012 - 0.0015 * P.z) / (vv + 0.01) * step(vv, limit);
        }

        float ao = 1.0 - saturate(occ * 0.14 * _AoStrength);
        ao = max(ao, 0.2);
        ao = lerp(ao, 1.0, smoothstep(70.0, 110.0, P.z));   // fades out in the distance
        return half4(ao, ao, ao, 1.0);
    }

    // ---- wet streets: screen-space reflections on the ground plane ----
    // Ground pixels (flat, near street height) march a reflected ray through the depth buffer; where it meets
    // something on screen (a building, a lit window, a car, a lamp) that colour is mirrored onto the wet asphalt,
    // broken up a little by rain ripples, strongest at grazing angles (Fresnel) and faded toward the screen edges.
    float4x4 _CamToWorld;
    float Hash21 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
    float VNoise (float2 p)
    {
        float2 i = floor(p), f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1.0), f.x), f.y);
    }
    // puddles: where the road is wet enough to hold a mirror (1) against rougher, damp asphalt (0). Wetter weather floods more of it.
    float PuddleMask (float2 wp, float wet)
    {
        float n = VNoise(wp * 0.16) * 0.55 + VNoise(wp * 0.45 + 7.3) * 0.3 + VNoise(wp * 1.7 + 3.1) * 0.15;
        float edge = lerp(0.62, 0.36, saturate(wet));
        return smoothstep(edge, edge + 0.07, n);
    }

    half4 fragSSR (v2f i) : SV_Target
    {
        half4 src = tex2D(_MainTex, i.uv);
        float2 uv = DepthUv(i.uv);
        float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
        if (Linear01Depth(raw) > 0.999) return src;
        float3 P = ViewPos(uv);
        float3 up = normalize(_UpView.xyz);
        float height = _WetSSR.y + dot(P, up);              // world height of this pixel
        float3 n = normalize(cross(ddy(P), ddx(P)));
        if (n.z > 0.0) n = -n;
        if (height > 0.5 || dot(n, up) < 0.9 || P.z > 160.0) return src;

        float3 V = normalize(P);
        // rain ripples: a small, moving wobble of the mirror normal
        float2 wp = float2(dot(P, float3(1, 0, 0)), P.z);
        float rip = sin(wp.x * 7.1 + _WetSSR.z * 6.0) * sin(wp.y * 6.3 - _WetSSR.z * 5.0);
        float3 N = normalize(up + float3(rip * 0.012, 0, rip * 0.012));
        float3 R = reflect(V, N);
        if (dot(R, up) <= 0.0) return src;

        float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
        float t = 0.4 + noise * 0.4;
        float3 hitCol = 0; float hit = 0;
        [loop] for (int k = 0; k < 40; k++)
        {
            float3 Q = P + R * t;
            if (Q.z < 0.2) break;
            float2 quv = (Q.xy / (Q.z * _ProjInfo.xy)) * 0.5 + 0.5;
            if (any(quv < 0.0) || any(quv > 1.0)) break;
            float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(quv, 0, 0)));
            float thick = max(0.6, t * 0.12);
            if (Q.z > d && Q.z - d < thick)
            {
                float2 edge = min(quv, 1.0 - quv);
                hit = saturate(min(edge.x, edge.y) * 12.0) * saturate(1.0 - t / 140.0);
                hitCol = tex2Dlod(_MainTex, float4(DepthUv(quv), 0, 0)).rgb;
                break;
            }
            t *= 1.13; t += 0.15;
        }
        float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(-V, N)), 5.0);
        float2 wxz = mul(_CamToWorld, float4(P.x, P.y, -P.z, 1.0)).xz;
        float pud = PuddleMask(wxz, _WetSSR.x);                  // mirror in puddles, rough damp asphalt elsewhere
        float rough = 1.0 - pud;
        if (hit > 0.0 && rough > 0.05)
        {
            // rough areas see a blurred reflection: average a few nearby screen samples
            float2 qa = (( (P + R * t).xy / ((P + R * t).z * _ProjInfo.xy)) * 0.5 + 0.5);
            float2 bl = rough * float2(0.010, 0.018);
            half3 s = hitCol;
            s += tex2Dlod(_MainTex, float4(DepthUv(saturate(qa + float2( bl.x, 0))), 0, 0)).rgb;
            s += tex2Dlod(_MainTex, float4(DepthUv(saturate(qa + float2(-bl.x, 0))), 0, 0)).rgb;
            s += tex2Dlod(_MainTex, float4(DepthUv(saturate(qa + float2(0,  bl.y))), 0, 0)).rgb;
            s += tex2Dlod(_MainTex, float4(DepthUv(saturate(qa + float2(0, -bl.y))), 0, 0)).rgb;
            hitCol = lerp(hitCol, s * 0.2, rough);
        }
        float k2 = saturate(_WetSSR.x) * hit * saturate(0.45 + fres * 1.6) * lerp(0.18, 1.0, pud);
        src.rgb = lerp(src.rgb, hitCol, k2);
        src.rgb *= lerp(1.0, 0.9, pud);                           // standing water sits a little darker than the damp asphalt around it
        return src;
    }

    half3 Filmic (half3 x)
    {
        return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
    }

    // rain on the lens: round drops that bend the picture behind them, a few sliding down; amount 0..1 sets how many
    float2 DropOffset (float2 uv, float amount)
    {
        float2 off = 0;
        float aspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
        [unroll] for (int layer = 0; layer < 2; layer++)
        {
            float2 grid = float2(7.0 * aspect, 7.0) * (layer == 0 ? 1.0 : 1.9);
            float2 p = uv * grid + layer * 17.3;
            float2 id = floor(p), f = frac(p) - 0.5;
            float h = Hash21(id), h2 = Hash21(id + 3.1), h3 = Hash21(id + 8.7);
            if (h > amount) continue;
            float slide = frac(_Time.y * (0.02 + 0.03 * h2) + h3);
            float2 c = float2((h2 - 0.5) * 0.45, 0.30 - 0.6 * slide * slide);
            float r = (layer == 0 ? 0.16 : 0.10) * (0.7 + 0.5 * h3);
            float2 d = (f - c) / r;
            float k = saturate(1.0 - dot(d, d));
            off += d * k * (layer == 0 ? 0.012 : 0.008) / float2(aspect, 1.0);   // a drop magnifies and flips what is behind it, gently
        }
        return off;
    }

    half4 fragFinal (v2f i) : SV_Target
    {
        float2 bloomUv = i.uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0.0)
            bloomUv.y = 1.0 - bloomUv.y;
        #endif

        float2 uv = i.uv;
        if (_HeatHaze > 0.001)
        {
            // hot air shimmers over distant ground: wobble the picture where it is far away
            float far = saturate(Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, bloomUv)) * 12.0 - 0.15);
            uv.x += sin(uv.y * 160.0 + _Time.y * 4.0) * cos(uv.x * 37.0 + _Time.y * 2.3) * 0.0016 * _HeatHaze * far;
        }
        if (_LensDrops > 0.001) uv += DropOffset(i.uv, _LensDrops);
        half3 c = tex2D(_MainTex, uv).rgb;
        c = max(0.0, c + (c - Box(i.uv, 1.0)) * _Sharpen);            // crisper edges
        c *= lerp(1.0, tex2D(_AoTex, bloomUv).r, _AoOn);              // contact shadows
        c += tex2D(_BloomTex, bloomUv).rgb * _Intensity;
        c += SunFlare(i.uv, bloomUv);                                    // sun glare and lens flare
        c += GodRays(i.uv, bloomUv, frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))));
        if (_AoOn > 1.5) return half4(tex2D(_AoTex, bloomUv).rrr, 1.0);   // development view: contact shadows only
        c *= _Exposure * _MoodGain.w;
        c = Filmic(c);
        c = lerp(c, ApplyLut(c), _Grade);                               // San Andreas colour grade
        // mood: cool blue nights, golden dusk, grey wet storms (gain tints the lights, lift tints the shadows)
        c = c * _MoodGain.rgb + _MoodLift.rgb * (1.0 - c);

        half grey = dot(c, half3(0.2126, 0.7152, 0.0722));
        c = lerp(grey.xxx, c, _Saturation * _MoodLift.w);
        c = (c - 0.5) * _Contrast + 0.5;

        float2 d = i.uv - 0.5;
        c *= 1.0 - dot(d, d) * _Vignette;
        float grain = frac(sin(dot(i.pos.xy + _Time.y * 60.0, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
        c += grain * _Grain;                                             // a touch of film grain hides banding
        return half4(saturate(c), 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPrefilter
            ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDown
            ENDCG }

        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUp
            ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFinal
            #pragma target 3.0
            ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragAO
            #pragma target 3.0
            ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragSSR
            #pragma target 3.0
            ENDCG }
    }
    Fallback Off
}
