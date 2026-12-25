// 中央の装置の青い光の柱（試作）。筒の面を足し合わせで描く。ふちほど濃く、上ほど明るい
Shader "ImpossibleLab/LabBeam"
{
    Properties
    {
        [HDR] _Color("色", Color) = (0.10, 0.42, 0.85, 1)
        _Lines("縦の線の数", Float) = 40
        _Strength("強さ", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Lines;
                half _Strength;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(v.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n); o.uv = v.uv;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 d = normalize(GetCameraPositionWS() - i.w);
                half rim = pow(1 - abs(dot(normalize(i.n), d)), 2.0);
                float u = i.uv.x * _Lines, f = abs(frac(u) - 0.5) / max(1e-4, fwidth(u));
                half ln = saturate(1.2 - f) * 0.7 * (0.4 + 0.6 * step(0.5, frac(floor(u) * 0.381966)));
                float w = i.uv.y * 6.0, g = abs(frac(w) - 0.5) / max(1e-4, fwidth(w));
                half ring = saturate(1.2 - g) * 0.5;
                half up = 0.25 + 0.75 * i.uv.y * i.uv.y + 0.6 * pow(1 - i.uv.y, 6);
                return half4(_Color.rgb * _Strength * up * (0.07 + 0.45 * rim + 0.55 * ln + 0.45 * ring), 0);
            }
            ENDHLSL
        }
    }
}
