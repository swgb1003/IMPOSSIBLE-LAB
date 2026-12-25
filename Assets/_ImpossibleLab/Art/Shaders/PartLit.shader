// 部品・試作品・実験の道具・人（不透明）。描き方は PartSurface.hlsl。性質の名前は URP の Lit と同じ（色の書き換え・GLB の書き出しがそのまま使える）。
// 隣の部品は箱か円柱で近似し、部品ごとに最大 4 つまで渡す（PartShading.cs が MaterialPropertyBlock で入れる）。
Shader "ImpossibleLab/PartLit"
{
    Properties
    {
        [MainTexture] _BaseMap("色", 2D) = "white" {}
        [MainColor] _BaseColor("色", Color) = (1,1,1,1)
        _Cutoff("切り抜き", Range(0.0, 1.0)) = 0.5
        _Smoothness("つや", Range(0.0, 1.0)) = 0.5
        _Metallic("金属", Range(0.0, 1.0)) = 0.0
        _BumpScale("凹凸の強さ", Float) = 1.0
        [Normal] _BumpMap("凹凸", 2D) = "bump" {}
        _OcclusionStrength("部品の中の陰り", Range(0.0, 1.0)) = 1.0
        [HDR] _EmissionColor("光", Color) = (0,0,0)
        [NoScaleOffset] _SurfMap("表面の質感", 2D) = "gray" {}
        _SurfTile("質感のくり返し（1 m あたり）", Float) = 6.25
        _SurfBump("質感の凹凸", Float) = 1
        _SurfColor("質感の濃淡", Float) = 1
        _SurfGloss("質感のつや", Float) = 1
        [HideInInspector] _Cloth("", Float) = 0
        _Surface("__surface", Float) = 0.0
        _AlphaClip("__clip", Float) = 0.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("裏面", Float) = 2.0
        // 切り抜く素材（髪）：ふちを MSAA でなめらかにし、透明度は画面に書かない（Quest は画面の透明度が低い所を黒と混ぜて表示する）
        [HideInInspector] _A2M("", Float) = 0
        [HideInInspector] _Mask("", Float) = 15
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_A2M]
            ColorMask [_Mask]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PartVert
            #pragma fragment Frag
            // 素材ごとの切り替え（実行中に作る素材でも欠けないよう、全部の組み合わせを作る）
            #pragma multi_compile_local _ _NORMALMAP _SURF
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "PartSurface.hlsl"

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Look s = PartLook(i, front);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half nv = saturate(dot(s.n, v)) + 1e-3;
                half3 f0 = lerp(0.04, s.albedo, s.metal), diffuse = s.albedo * (1.0 - s.metal);
                half2 gain = _PhotoProbe.w > 0.5 ? _PhotoGain.xy : half2(1, 1);

                // すき間の陰りは、明るい色ほど周りの照り返しで浅くなる
                half3 bounce = 1.0 / (1.0 + (1.0 / max(s.ao, 0.02) - 1.0) * (1.0 - 0.45 * diffuse));
                half3 light = SampleSH(s.n) * gain.x * bounce;

                Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = lerp(l.shadowAttenuation, 1.0, GetMainLightShadowFade(i.positionWS)) * l.distanceAttenuation;
                half3 k = l.color * (gain.y * saturate(dot(s.n, l.direction)) * shadow * lerp(1.0, s.ao, 0.5));
                light += k;
                half3 spec = k * PartSpecular(s.n, v, l.direction, s.rough) * f0;
            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint q = 0u; q < count; q++)
                {
                    Light a = GetAdditionalLight(q, i.positionWS);
                    half3 e = a.color * (a.distanceAttenuation * a.shadowAttenuation * saturate(dot(s.n, a.direction)));
                    light += e; spec += e * PartSpecular(s.n, v, a.direction, s.rough) * f0;
                }
            #endif
                half shut = saturate(pow(nv + s.ao, exp2(-16.0 * s.rough - 1.0)) - 1.0 + s.ao);
                spec += PartReflection(i.positionWS, reflect(-v, s.n), s.rough) * PhotoFresnel(f0, s.rough, nv) * shut;
                half3 c = diffuse * light + spec + s.emission;
                c = MixFog(PartFinish(c, i.positionCS.xy), i.aoFog.y);
                return half4(c, s.alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #define ILAB_SHADOW
            #include "PartDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "PartDepth.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
