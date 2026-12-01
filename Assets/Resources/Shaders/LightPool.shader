// Pools of light on the ground under street lamps and in front of car headlights, and soft glows
// around lit bulbs. Additive, so they only ever brighten what is under them; they fade out in fog.
Shader "PalmCity/LightPool"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.8, 0.55, 1)
        _Intensity ("Intensity", Float) = 0
        _Shape ("0 round pool, 1 headlight throw", Float) = 0
        _ClipV ("Cut off beyond this v (pavement-height pools stop at the kerb)", Float) = 2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Intensity;
            float _Shape;
            float _ClipV;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };

            v2f vert (appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(_ClipV - i.uv.y);
                float2 p = i.uv * 2.0 - 1.0;
                float a;
                if (_Shape < 0.5)
                {
                    float r = length(p);
                    a = saturate(1.0 - r);
                    a = a * a * (0.6 + 0.4 * a);              // bright centre, long soft falloff
                }
                else
                {
                    // headlight throw: v runs away from the car, widening and fading with distance
                    float along = i.uv.y;
                    float width = lerp(0.35, 1.0, along);
                    float across = saturate(1.0 - abs(p.x) / width);
                    a = across * across * saturate(along * 6.0) * pow(saturate(1.0 - along), 1.6);
                }
                fixed4 col = fixed4(_Color.rgb * (a * _Intensity), 0);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
