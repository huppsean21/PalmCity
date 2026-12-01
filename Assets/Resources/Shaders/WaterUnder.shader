// The underside of the sea, seen by a swimmer: outside Snell's window (about 48.6 degrees from straight up)
// the surface is a rippling teal total-internal-reflection mirror of the water below; inside it the bright sky
// shows through, with a lighter rim at the window's edge. Drawn only from below; the fog of the underwater view
// fades it into the haze with distance.
Shader "PalmCity/WaterUnder"
{
    Properties
    {
        _Mirror ("Mirror (reflected water)", Color) = (0.07, 0.30, 0.32, 1)
        _Window ("Snell's window (sky)", Color) = (0.55, 0.78, 0.84, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Mirror, _Window;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // only a swimmer under the sheet sees it
                clip(i.wpos.y - _WorldSpaceCameraPos.y - 0.001);

                float2 p = i.wpos.xz;
                float t = _Time.y;
                float2 slope = float2(0.0, 0.0);
                slope += float2(0.80, 0.60) * cos(dot(p, float2(0.80, 0.60)) * 0.35 + t * 1.1) * 0.10;
                slope += float2(-0.50, 0.86) * cos(dot(p, float2(-0.50, 0.86)) * 0.90 + t * 1.7) * 0.07;
                slope += float2(0.30, -0.95) * cos(dot(p, float2(0.30, -0.95)) * 2.30 + t * 2.6) * 0.05;
                slope += float2(-0.90, -0.40) * cos(dot(p, float2(-0.90, -0.40)) * 5.10 + t * 3.4) * 0.03;

                float3 up = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 v = normalize(i.wpos - _WorldSpaceCameraPos);       // from the eye up to the sheet
                float cosI = saturate(dot(v, up));

                // ripple shimmer on the mirror, strongest on the steep wave flanks
                float shimmer = 0.80 + 2.2 * length(slope);
                float3 mirror = _Mirror.rgb * shimmer;

                // Snell's window: cos(48.6 deg) = 0.661, softened by the ripples
                // (a soft edge: a narrow rim read as a hard seam across the shot)
                float win = smoothstep(0.56, 0.74, cosI);
                float3 sky = _Window.rgb * lerp(0.75, 1.0, smoothstep(0.66, 1.0, cosI));
                float rim = exp(-pow((cosI - 0.665) * 9.0, 2.0)) * 0.08;
                float3 col = lerp(mirror, sky, win) + rim * float3(0.6, 0.85, 0.85);
                col = min(col, 0.9);                                          // never blown out under water

                // the underwater haze, applied by hand so it holds whatever fog variants the build keeps
                // (exp2, as the underwater view sets it)
                float fd = unity_FogParams.x * distance(i.wpos, _WorldSpaceCameraPos);
                float keep = saturate(exp2(-fd * fd));
                col = lerp(unity_FogColor.rgb, col, keep);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}
