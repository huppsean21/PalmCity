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
    sampler2D _LutTex;
    float _Grade, _HeatHaze;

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
        float limit = _AoRadius * _AoRadius * 4.0;

        float occ = 0.0;
        for (int k = 0; k < 10; k++)
        {
            float a = (k + noise) * 2.39996;
            float r = sqrt((k + 0.5) / 10.0) * _AoRadius;
            float3 v = ViewPos(uv + float2(cos(a), sin(a)) * r * metre) - P;
            float vv = dot(v, v);
            occ += max(0.0, dot(v, n) - 0.012 - 0.0015 * P.z) / (vv + 0.01) * step(vv, limit);
        }

        float ao = 1.0 - saturate(occ * 0.14 * _AoStrength);
        ao = max(ao, 0.25);
        ao = lerp(ao, 1.0, smoothstep(70.0, 110.0, P.z));   // fades out in the distance
        return half4(ao, ao, ao, 1.0);
    }

    half3 Filmic (half3 x)
    {
        return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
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
        half3 c = tex2D(_MainTex, uv).rgb;
        c = max(0.0, c + (c - Box(i.uv, 1.0)) * _Sharpen);            // crisper edges
        c *= lerp(1.0, tex2D(_AoTex, bloomUv).r, _AoOn);              // contact shadows
        c += tex2D(_BloomTex, bloomUv).rgb * _Intensity;
        if (_AoOn > 1.5) return half4(tex2D(_AoTex, bloomUv).rrr, 1.0);   // development view: contact shadows only
        c *= _Exposure;
        c = Filmic(c);
        c = lerp(c, ApplyLut(c), _Grade);                               // San Andreas colour grade

        half grey = dot(c, half3(0.2126, 0.7152, 0.0722));
        c = lerp(grey.xxx, c, _Saturation);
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
    }
    Fallback Off
}
