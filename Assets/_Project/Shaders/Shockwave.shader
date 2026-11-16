// The shockwave of a bursting brick: a sphere that only glows at its rim,
// so it reads as an expanding ring (the Blender material does the same with
// a Layer Weight node). Additive, so it brightens what is behind it.
Shader "NumberCannon/Shockwave"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (2.4, 0.75, 0.12, 1)
        _Sharpness ("Rim Sharpness", Float) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

        Lighting Off
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
            };

            half4 _BaseColor;
            float _Sharpness;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);

                // direction towards the camera (works for orthographic cameras too)
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.view = unity_OrthoParams.w > 0.5
                    ? UNITY_MATRIX_V[2].xyz
                    : normalize(_WorldSpaceCameraPos - world);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float facing = abs(dot(normalize(i.normal), normalize(i.view)));
                float rim = pow(1.0 - facing, _Sharpness);
                return half4(_BaseColor.rgb * rim, 1);
            }
            ENDCG
        }
    }
}
