// 透ける部品：傘の布・透明ビニール・ガラス・透明な樹脂。描き方は PartSurface.hlsl。
//   _Cloth 1＝布（光を散らし、裏から当たる光も通す）、0＝ガラス・樹脂（すきとおり、ふちほど濃く映り込む）
Shader "ImpossibleLab/PartClear"
{
    Properties
    {
        [MainTexture] _BaseMap("色", 2D) = "white" {}
        [MainColor] _BaseColor("色（A：濃さ）", Color) = (1,1,1,0.3)
        _Cutoff("切り抜き", Range(0.0, 1.0)) = 0.5
        _Smoothness("つや", Range(0.0, 1.0)) = 0.9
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
        _Cloth("布", Float) = 0
        _Surface("__surface", Float) = 1.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("裏面", Float) = 2.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PartVert
            #pragma fragment Frag
            #pragma multi_compile_local _ _SURF
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "PartSurface.hlsl"

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Look s = PartLook(i, front);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half nv = saturate(abs(dot(s.n, v))) + 1e-3;
                half2 gain = _PhotoProbe.w > 0.5 ? _PhotoGain.xy : half2(1, 1);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = lerp(l.shadowAttenuation, 1.0, GetMainLightShadowFade(i.positionWS));
                half nl = dot(s.n, l.direction);
                half3 key = l.color * gain.y * l.distanceAttenuation;

                // 布は、表と裏の両方から来る光で明るくなる。斜めから見ると厚みの分だけ濃い
                half through = lerp(0.35, 0.45, _Cloth);
                half3 light = (SampleSH(s.n) * (1 - through) + SampleSH(-s.n) * through) * gain.x * s.ao;
                light += key * (saturate(nl) * shadow * (1 - through) + saturate(-nl) * through);
                half a = 1.0 - pow(1.0 - min(s.alpha, 0.98), min(3.0, 1.0 / max(nv, 0.2)));
                half3 f = PhotoFresnel(0.04, s.rough, nv);
                half3 spec = PartReflection(i.positionWS, reflect(-v, s.n), s.rough) * f * lerp(1.7, 1.0, _Cloth);      // 薄い板は裏の面でも映る
                spec += key * saturate(nl) * shadow * PartSpecular(s.n, v, l.direction, s.rough) * 0.04;
                half3 c = s.albedo * light * a + spec + s.emission;
                half cover = saturate(a + f.g * (1 - a));
                c = MixFog(PartFinish(c / max(cover, 0.02), i.positionCS.xy), i.aoFog.y);
                return half4(c * cover, cover);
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
            #pragma multi_compile_instancing
            #define ILAB_SHADOW
            #include "PartDepth.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
