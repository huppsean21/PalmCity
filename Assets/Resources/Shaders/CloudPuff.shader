// Cumulus as camera-facing impostor puffs, the way San Andreas draws its sky: each puff is a quad that always faces the
// viewer, carrying a procedurally generated self-shaded cloud sprite (lit cauliflower tops, darker flat base, silver rim).
// The sprites sit on a dome around the camera (they follow it in x/z, so they stay at "infinity"), are tinted by the time
// of day, thinned or thickened by the weather, hazed toward the horizon, and depth-tested against the city.
Shader "PalmCity/CloudPuff"
{
    Properties
    {
        _MainTex ("Puff atlas (rgb = baked light, a = soft coverage field)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Cover ("Coverage threshold", Range(0, 1.2)) = 0.5
        _Dark ("Weather darkening", Range(0, 1)) = 0
        _SunDir ("Direction to the sun", Vector) = (0, 1, 0, 0)
        _SunTint ("Sun-side tint", Color) = (1, 0.97, 0.9, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color, _SunTint;
            float _Cover, _Dark;
            float4 _SunDir;

            struct appdata
            {
                float4 vertex : POSITION;   // puff centre, metres from the camera's x/z at sea level
                float4 uv : TEXCOORD0;      // xy = atlas uv, zw = local 0..1 across the sprite
                float2 corner : TEXCOORD1;  // billboard offset in metres (x right, y up)
                float4 color : COLOR;       // r = weather draw, g = brightness, b = haze scale
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;    // x = sun-side lighting across the sprite, y = coverage, z = haze, w = brightness
                float2 loc : TEXCOORD2;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 c = float3(_WorldSpaceCameraPos.x + v.vertex.x, v.vertex.y, _WorldSpaceCameraPos.z + v.vertex.z);
                float3 toCam = normalize(_WorldSpaceCameraPos - c);
                float3 right = normalize(cross(float3(0, 1, 0), toCam));
                float3 up = cross(toCam, right);
                float3 wp = c + right * v.corner.x + up * v.corner.y;
                o.pos = UnityWorldToClipPos(float4(wp, 1));
                o.uv = v.uv.xy;
                o.loc = v.uv.zw;
                float2 sunScreen = float2(dot(_SunDir.xyz, right), dot(_SunDir.xyz, up));
                o.data.yz = float2(saturate((_Cover - v.color.r) * 7.0), v.color.b);
                o.data.w = v.color.g;
                // the sun's direction in the sprite's own plane (the fragment brightens that side)
                o.data.x = atan2(sunScreen.y, sunScreen.x);
                o.data.z *= saturate(1.0 - normalize(c).y * 2.6) * 0.55;
                // fade out right at the horizon
                o.data.y *= saturate((normalize(c).y - 0.05) / 0.07);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                // crisp, anti-aliased silhouette from the soft coverage field: the edge sits at 0.5 and is one pixel wide
                float w = max(fwidth(t.a), 1e-4);
                float a = saturate((t.a - 0.5) / w + 0.5);
                float2 p = (i.loc - float2(0.5, 0.35)) * float2(2.0, 1.0);
                float2 sdir = float2(cos(i.data.x), sin(i.data.x));
                float side = dot(p, sdir);                 // + toward the sun side
                float3 rgb = t.rgb * (1.0 + 0.16 * side) * i.data.w;
                rgb = lerp(rgb, rgb * _SunTint.rgb, saturate(side * 0.5 + 0.5) * 0.5);
                rgb *= _Color.rgb;
                rgb *= lerp(1.0, 0.52, _Dark);
                rgb = lerp(rgb, unity_FogColor.rgb, i.data.z);
                return fixed4(rgb, a * _Color.a * i.data.y);
            }
            ENDCG
        }
    }
}
