// 影と奥行きのパス（PartLit・PartClear）
#include "PartSurface.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
struct DepthIn { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct DepthOut { float4 p : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
DepthOut Vert(DepthIn v)
{
    DepthOut o = (DepthOut)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
#if defined(ILAB_SHADOW)
    o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.p.xyz), TransformObjectToWorldNormal(v.n), _LightDirection)));
#else
    o.p = TransformObjectToHClip(v.p.xyz);
#endif
    return o;
}
half Frag(DepthOut i) : SV_Target
{
#if defined(_ALPHATEST_ON)
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
#endif
    return i.p.z;
}
