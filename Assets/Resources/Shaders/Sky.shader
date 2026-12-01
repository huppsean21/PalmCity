// Photographed sky (Poly Haven CC0 HDRIs) for the built-in pipeline. Blends day, dusk, night and overcast
// panoramas by time of day and weather, turns each so its sun sits where the game's sun is, and flashes for lightning.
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

            sampler2D _Day, _Dusk, _Night, _Overcast;
            float _Exposure, _DuskW, _NightW, _Cloud, _Flash, _SunAng, _HazeAmount;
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
                c = lerp(c, over * lerp(1.0, 0.35, _DuskW), _Cloud);
                c = lerp(c, night * lerp(1.0, 0.6, _Cloud), _NightW);
                c *= _Tint.rgb;
                // the panoramas' sun is a hot HDR spot (up to 12x): left alone it bloomed into a blown-out white ball. Roll the
                // bright core off softly so it stays a small disc with a glow, and turn it amber as it sinks toward the horizon
                half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
                float hot = saturate((lum - 1.2) / 3.0);
                float low = (1.0 - saturate(d.y * 4.0)) * _DuskW;
                c *= rcp(1.0 + max(0.0, lum - 2.0) * 0.45);
                c *= lerp(1.0, half3(1.0, 0.66, 0.38), hot * saturate(0.35 + low));
                // smog: the low sky fades into the haze colour, like San Andreas' brown distance
                float h = saturate(1.0 - up.y * 3.0);
                c = lerp(c, _HorizonHaze.rgb, h * h * _HazeAmount);
                c += _Flash * half3(0.75, 0.8, 1.0) * (0.4 + 0.6 * saturate(up.y * 2.0));
                return half4(c * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
