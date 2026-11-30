// Leaves and palm fronds: flat cards with a cut-out leaf texture, lit from both sides,
// moving in the wind and casting leaf-shaped shadows.
Shader "PalmCity/Leaves"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Leaves", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.4
        _Wind ("Wind strength", Float) = 0.12
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert alphatest:_Cutoff addshadow fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        float _Wind;

        struct Input
        {
            float2 uv_MainTex;
            fixed4 color : COLOR;
        };

        void vert (inout appdata_full v)
        {
            // vertex colour red says how freely this point moves
            float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            float phase = worldPos.x * 0.6 + worldPos.y * 0.4 + worldPos.z * 0.5;
            float3 push = float3(
                sin(_Time.y * 1.3 + phase),
                sin(_Time.y * 2.1 + phase * 1.7) * 0.5,
                sin(_Time.y * 1.6 + phase * 1.3));
            v.vertex.xyz += mul(unity_WorldToObject, float4(push * (_Wind * v.color.r), 0.0)).xyz;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            fixed3 c = tex.rgb * _Color.rgb * IN.color.g;
            o.Albedo = c;
            o.Emission = c * 0.12;   // sunlight glowing through leaves
            o.Alpha = tex.a;
        }
        ENDCG
    }
    FallBack Off
}
