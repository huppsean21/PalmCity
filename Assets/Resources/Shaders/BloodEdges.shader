// Taking damage: blood creeps in round the screen edges (GTA V style), splotchy rather than a smooth ring,
// fading as the player recovers. _Amount 0..1 is driven by BloodEdges.cs.
Shader "Hidden/PalmCity/BloodEdges"
{
    Properties { _MainTex ("", 2D) = "white" {} _Amount ("Amount", Range(0, 1)) = 0 }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Amount;

            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float2 d = (i.uv - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float r = length(d);
                float blot = noise(i.uv * 9.0) * 0.6 + noise(i.uv * 23.0) * 0.4;
                // the reach inward grows with the amount; blotches push it in unevenly
                float reach = lerp(0.95, 0.42, _Amount) - blot * 0.18 * _Amount;
                float m = smoothstep(reach, reach + 0.22, r) * saturate(_Amount * 1.6);
                float3 blood = c.rgb * float3(0.42, 0.06, 0.05) + float3(0.20, 0.0, 0.0);
                c.rgb = lerp(c.rgb, blood, m * 0.9);
                return c;
            }
            ENDCG
        }
    }
}
