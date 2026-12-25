// 写真のような実験場の雨粒と、はねた水（2026-12-24、D-105）。計算した軌跡の粒（RainLabController）を、細くすきとおった筋で描く。
//   色は、雨粒を通して見える部屋の光（上の明るい所が入る）。点の色が白に近くない粒（人に当たった粒の橙）は、その色を混ぜる
Shader "ImpossibleLab/RainDrop"
{
    Properties
    {
        _Alpha("濃さ", Range(0, 1)) = 0.5
        _Bright("明るさ", Range(0, 4)) = 1.3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_ImpossibleLab/Art/LabPhoto/PhotoEnv.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Alpha, _Bright;
            CBUFFER_END
            TEXTURECUBE(_PhotoCube); SAMPLER(sampler_PhotoCube);
            TEXTURECUBE(_PhotoSky); SAMPLER(sampler_PhotoSky);
            TEXTURE3D_HALF(_PhotoLut); SAMPLER(sampler_PhotoLut);
            float4 _PhotoAt, _PhotoProbe;

            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            V Vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(v.p.xyz), e = w - GetCameraPositionWS();
                o.cs = TransformWorldToHClip(w); o.c = v.c; o.uv = v.uv * 2 - 1;
                float d = length(e);
                half3 c = 0.55;
                if (_PhotoProbe.w > 0.5)
                {
                    // 粒はレンズのように、向こう側の景色を上下さかさに集める：向こうの上の方の明るさ
                    float3 r = normalize(e); r.y = abs(r.y) + 0.35;
                    half4 t = SAMPLE_TEXTURECUBE_LOD(_PhotoCube, sampler_PhotoCube, r, 4);
                    c = Unpack8(t.rgb) + t.a * Unpack8(SAMPLE_TEXTURECUBE_LOD(_PhotoSky, sampler_PhotoSky, r, 3).rgb);
                }
                o.light = half4(c * _Bright, saturate((d - 0.25) / 0.6));      // 目のすぐ前の粒は、うすくする
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half2 q = saturate(1 - i.uv * i.uv);
                half a = q.x * q.y * _Alpha * i.c.a * i.light.a;
                half tint = saturate((max(i.c.r, max(i.c.g, i.c.b)) - min(i.c.r, min(i.c.g, i.c.b))) * 1.6 - 0.35);
                half3 c = i.light.rgb;
                if (_PhotoProbe.w > 0.5) c = PhotoFinish(TEXTURE3D_ARGS(_PhotoLut, sampler_PhotoLut), c, i.cs.xy);
                c = lerp(c, i.c.rgb, tint);
                a = saturate(a * (1 + tint));
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
