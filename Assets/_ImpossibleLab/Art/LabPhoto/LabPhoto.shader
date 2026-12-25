// 写真のような研究所（2026-12-23、D-104）の描き方。光は前もって計算して画像に焼いてあり、実行中の灯は使わない。
//   実行中に受けるのは、床と発明台の上に落ちる動く物（試作品・人・アーム）の影だけ（_RECEIVE_MOVING）。
//   見え方 = 色 × 焼いた光 ＋ 映り込み（粗さごとにぼかした部屋の全天球画像。部屋の形に合わせて引く位置をずらす）
//   最後に、計算画（Blender の AgX）と同じ色の仕上げを 32³ の表で掛ける。画面全体の後処理は要らない。
// 光と映り込みの画像は x = sqrt(L / (1 + L)) で 8 bit に詰めてある。
Shader "ImpossibleLab/LabPhoto"
{
    Properties
    {
        [KeywordEnum(Paint, Tex, Flat, Prop, Glow, Screen, Window, Glass)] _Kind("種類", Float) = 0
        [MainTexture] _BaseMap("色（A：粗さ）", 2D) = "white" {}
        [MainColor] _BaseColor("色", Color) = (1,1,1,1)
        [Normal][NoScaleOffset] _BumpMap("凹凸", 2D) = "bump" {}
        _BumpScale("凹凸の強さ", Float) = 1
        [NoScaleOffset] _ArmMap("小物（G：粗さ、B：金属）", 2D) = "white" {}
        _Rough("粗さ（画像のときは足す値）", Float) = 0
        _Metal("金属", Float) = 0
        [NoScaleOffset] _LightTex("焼いた光", 2D) = "gray" {}
        [NoScaleOffset] _EnvCube("部屋の映り込み（A：窓の外が見えている割合）", Cube) = "black" {}
        [NoScaleOffset] _SkyCube("外の景色の映り込み", Cube) = "black" {}
        [NoScaleOffset] _Lut("色の仕上げ", 3D) = "" {}
        [NoScaleOffset] _TableSide("床に映る発明台", 2D) = "black" {}
        _Power("光る強さ", Float) = 1
        [HideInInspector] _RoomAt("部屋の原点", Vector) = (0,0,0,0)
        [HideInInspector] _RoomLo("箱形の部屋の小さい側", Vector) = (-10,0,-12,0)
        [HideInInspector] _RoomHi("大きい側（w：トンネルの中での奥の端）", Vector) = (10,8.6,8.2,19)
        [HideInInspector] _RoomProbe("映り込みを写した場所", Vector) = (0,1.9,-1.6,0)
        [Toggle(_ROOM_BOX)] _RoomBox("箱形の部屋（実験場）", Float) = 0
        [Toggle(_WET)] _Wet("濡れた床（焼いた光の A が濡れ具合）", Float) = 0
        _Pano("景色の範囲（方位の始まり・幅、高さの始まり・幅。度）", Vector) = (-95, 265, -25, 90)
        [Toggle(_RECEIVE_MOVING)] _ReceiveMoving("動く物の影を受ける", Float) = 0
        [Toggle(_GATE_CLIP)] _GateClip("ゲートの枠の外へ出た扉を描かない", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("切り抜き", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("裏面", Float) = 2
        [HideInInspector] _Amb0("まわりの明るさの式", Vector) = (0,0,0,0.4)
        [HideInInspector] _Amb1("", Vector) = (0,0,0,0)
        [HideInInspector] _Amb2("", Float) = 0
        [HideInInspector] _Src("", Float) = 1
        [HideInInspector] _Dst("", Float) = 0
        [HideInInspector] _ZWrite("", Float) = 1
        [HideInInspector] _A2M("", Float) = 0
        [HideInInspector] _Mask("画面に書く色（切り抜く素材は 14＝透明度を書かない。Quest は画面の透明度が低い所を黒と混ぜて表示する）", Float) = 15
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Assets/_ImpossibleLab/Art/LabPhoto/PhotoEnv.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _Pano;
            float4 _RoomAt, _RoomLo, _RoomHi, _RoomProbe;
            half4 _Amb0, _Amb1;
            half _Amb2, _BumpScale, _Rough, _Metal, _Power;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZWrite]
            Cull [_Cull]
            AlphaToMask [_A2M]
            ColorMask [_Mask]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _KIND_PAINT _KIND_TEX _KIND_FLAT _KIND_PROP _KIND_GLOW _KIND_SCREEN _KIND_WINDOW _KIND_GLASS
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _TABLE_REFLECTION
            #pragma shader_feature_local_fragment _RECEIVE_MOVING
            #pragma shader_feature_local_fragment _GATE_CLIP
            #pragma shader_feature_local_fragment _ROOM_BOX
            #pragma shader_feature_local_fragment _WET
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #if defined(_RECEIVE_MOVING)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #endif

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_ArmMap); SAMPLER(sampler_ArmMap);
            TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
            TEXTURE2D(_TableSide); SAMPLER(sampler_TableSide);
            TEXTURECUBE(_EnvCube); SAMPLER(sampler_EnvCube);
            TEXTURECUBE(_SkyCube); SAMPLER(sampler_SkyCube);
            TEXTURE3D_HALF(_Lut); SAMPLER(sampler_Lut);

            // 研究所の形（外壁の内側の半径・天井）。実験場は箱形で、大きさは素材で渡す（_ROOM_BOX）
            #define ROOM_R 10.9
            #define ROOM_H 8.0

            // 実験の雨（RainLabController）。x：いま降っている強さ、y：これまでに濡れた度合い、z：時間（秒）、w：雨が落ちる範囲の半分（m）
            float4 _IlabRain;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                half4 color : COLOR;
                float2 mr : TEXCOORD0;      // 並びは LabPhotoMeshes.cs が詰めたもの（TEXCOORD1 はビルドで精度を落とされない）
                float2 uv : TEXCOORD1;
                float2 lm : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            #if defined(_NORMALMAP)
                half4 tangentWS : TEXCOORD3;
            #endif
                half3 color : TEXCOORD4;
                half2 mr : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(TRANSFORM_TEX(v.uv, _BaseMap), v.lm);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if defined(_NORMALMAP)
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
            #endif
            #if defined(_KIND_PAINT) || defined(_KIND_GLOW)
                o.color = SRGBToLinear(v.color.rgb);            // 塗装の色（sRGB の値で入れてある）
            #else
                o.color = v.color.rgb;                          // 小物に焼いた光（詰めたまま）
            #endif
                o.mr = v.mr;
                return o;
            }

            half3 Finish(half3 c, float2 pix) { return PhotoFinish(TEXTURE3D_ARGS(_Lut, sampler_Lut), c, pix); }

            // 部屋の壁・床・天井に当たる所まで伸ばしてから、全天球画像を引く（p は部屋の原点からの位置）
            half4 RoomOnly(float3 p, float3 r, half lod)
            {
            #if defined(_ROOM_BOX)
                float t = RoomReachBox(p, r, _RoomLo.xyz, _RoomHi);
            #else
                float t = RoomReachRound(p, r, ROOM_R, ROOM_H);
            #endif
                half4 e = SAMPLE_TEXTURECUBE_LOD(_EnvCube, sampler_EnvCube, p + r * t - _RoomProbe.xyz, lod);
                return half4(Unpack8(e.rgb), e.a);
            }

            half3 Sky(float3 r, half lod) { return Unpack8(SAMPLE_TEXTURECUBE_LOD(_SkyCube, sampler_SkyCube, r, lod).rgb); }

            half Lod(half rough) { return RoomLod(rough); }

            // 部屋の中は近くにあるので位置で補正し、窓の外は遠くにあるので向きだけで引く
            half3 Room(float3 p, float3 r, half rough)
            {
                half4 e = RoomOnly(p, r, Lod(rough));
                half3 c = e.rgb;
                UNITY_BRANCH if (e.a > 0.004) c += e.a * Sky(r, max(0, Lod(rough) - 1));
                return c;
            }

            // 面の向きから来る光のおおよそ（images.py が映り込みの画像から合わせた 2 次の式）
            half Around(half3 n)
            {
                return max(0.02, dot(_Amb0, half4(n, 1)) + dot(_Amb1, half4(n.x * n.y, n.y * n.z, n.z * n.z, n.z * n.x)) + _Amb2 * (n.x * n.x - n.y * n.y));
            }

            // 面の向きから来る光のおおよそ（焼いた光と比べて、陰の所の映り込みを弱める）
            half Shade(half3 light, half3 n, half rough)
            {
                half k = saturate(dot(light, half3(0.3, 0.6, 0.1)) / Around(n) * 1.4);
                return lerp(0.35 + 0.65 * k, k, saturate(rough * 1.6));
            }

            half3 Fresnel(half3 f0, half rough, half nv) { return PhotoFresnel(f0, rough, nv); }

            // 雨粒の輪：床を 25 cm の升に分け、升ごとに時間をずらして 1 つずつ広がる輪を描く。返り値：面の傾き（xz）
            float2 Ripple(float2 p, float time)
            {
                float2 cell = floor(p), f = frac(p) - 0.5;
                float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)))) * 43758.5453);
                float t = frac(time * (0.9 + 0.5 * h.x) + h.y);
                f -= (h.yz - 0.5) * 0.5;
                float d = length(f), ring = t * 0.42;
                float w = sin(clamp((d - ring) * 42.0, -4.7, 4.7)) * saturate(1 - abs(d - ring) * 9.0) * (1 - t) * (1 - t) * saturate(4.5 - d * 12.0);
                return f / max(d, 1e-3) * w;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            #if defined(_GATE_CLIP)
                clip(2.05 - abs(i.positionWS.z));               // 開いた扉は枠（幅 ±2.1 m）の中に入る。はみ出す分は描かない
            #endif
                half3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float3 at = i.positionWS - _RoomAt.xyz;         // 部屋の原点からの位置
                half3 n = normalize(i.normalWS);
                if (!front) n = -n;

            #if defined(_KIND_GLOW)
                return half4(Finish(i.color * _Power, i.positionCS.xy), 1);
            #elif defined(_KIND_WINDOW)
                // 景色は遠くの球に貼ったものとして、窓の面に直接描く
                float3 d = -v;
                float b = dot(at, d), c = dot(at, at) - 60.0 * 60.0;
                float3 q = normalize(at + d * (-b + sqrt(b * b - c)) - float3(0, 1.6, 0));
                float az = degrees(atan2(q.x, q.z)), el = degrees(asin(clamp(q.y, -1, 1)));
                float u = az - _Pano.x; u -= 360.0 * floor(u / 360.0);
                if (u > _Pano.y) u = u > 290.0 ? 360.0 - u : 2.0 * _Pano.y - u;      // 画像の無い向き（実験場の左の奥の窓）は、端で折り返してつなぐ
                float2 uv = float2(u / _Pano.y, (el - _Pano.z) / _Pano.w);
                float2 px = float2(length(ddx(q)), length(ddy(q))) * 1328.0;     // 景色の画像は 1 ラジアンあたり 1328 画素
                half3 bg = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, saturate(uv), max(0, log2(max(px.x, px.y)) - 0.25)).rgb;
                half nv = saturate(dot(n, v));
                UNITY_BRANCH if (_Power < 0.5) return half4(bg, 1);          // ガラスの無い所（トンネルの先）の景色
                half3 rf = Room(at, reflect(-v, n), 0.30) * (0.04 + 0.96 * pow(1 - nv, 5)) * 0.7;
                return half4(bg * (1 - Fresnel(0.04, 0, nv)) + Finish(rf, i.positionCS.xy), 1);
            #elif defined(_KIND_GLASS)
                half nv = saturate(dot(n, v));
                half f = saturate(0.05 + 0.95 * pow(1 - nv, 5));
                half3 rf = Room(at, reflect(-v, n), 0.28) * f * 0.6;
                return half4(Finish(rf, i.positionCS.xy) , saturate(f + 0.05));
            #else
                half3 albedo = _BaseColor.rgb;
                half rough = _Rough, metal = _Metal, alpha = 1;
                half3 light;
                #if defined(_KIND_PAINT)
                    albedo = i.color; metal = i.mr.x; rough = i.mr.y;
                #elif defined(_KIND_TEX)
                    half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                    albedo *= t.rgb; rough += t.a;
                #elif defined(_KIND_PROP)
                    half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                    #if defined(_ALPHATEST_ON)
                        t.a = saturate((t.a - 0.5) / max(fwidth(t.a), 0.0001) + 0.5);
                        clip(t.a - 0.01);
                        alpha = t.a;
                    #endif
                    albedo *= t.rgb;
                    half3 arm = SAMPLE_TEXTURE2D(_ArmMap, sampler_ArmMap, i.uv.xy).rgb;
                    rough *= arm.g; metal *= arm.b;
                #elif defined(_KIND_SCREEN)
                    half3 pic = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb;
                    half nvs = saturate(dot(n, v));
                    half3 rs = Room(at, reflect(-v, n), 0.18) * Fresnel(0.04, 0.18, nvs);
                    return half4(Finish(pic * _Power + rs, i.positionCS.xy), 1);
                #endif
                #if defined(_KIND_PROP)
                    light = Unpack8(i.color);
                #else
                    half4 baked = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv.zw);
                    light = Unpack8(baked.rgb);
                #endif
                half moving = 1;
                #if defined(_RECEIVE_MOVING) && defined(_MAIN_LIGHT_SHADOWS)
                    // 動く物の影。上を向いた面だけに、灯の影の濃さ（Shadow Strength）で落とす
                    moving = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS)), 1, max(GetMainLightShadowFade(i.positionWS), saturate(4 - 5 * i.normalWS.y)));
                    light *= moving;
                #endif
                half3 g = n;
                half bumpy = 1;
                #if defined(_WET)
                    // 濡れた所：色が濃く、つやが出る。水たまりは鏡のように平ら（計算画の materials.py の wet_floor と同じ値）
                    half wet = baked.a;
                    half2 edge = saturate((_IlabRain.w - abs(at.xz)) * 0.9 + 0.5);
                    half under = edge.x * edge.y;
                    wet = saturate(max(wet, under * _IlabRain.y * (0.62 + 0.75 * baked.a)));
                    half damp = saturate(wet / 0.6);
                    albedo *= lerp(1.0, 0.5, damp);
                    rough = lerp(rough, 0.03, wet);
                    bumpy = lerp(1.0, 0.1, smoothstep(0.55, 0.9, wet));
                    float2 ring = 0;
                    UNITY_BRANCH if (_IlabRain.x > 0.01 && under > 0.01)
                        ring = (Ripple(at.xz * 4.0, _IlabRain.z) + Ripple(at.xz * 4.0 + 17.37, _IlabRain.z * 1.13 + 0.37)) * (_IlabRain.x * under * damp * 0.16);
                #endif
                #if defined(_NORMALMAP)
                    half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy), _BumpScale * bumpy);
                    half3 bt = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;
                    n = normalize(mul(nt, half3x3(i.tangentWS.xyz, bt, i.normalWS)));
                    if (!front) n = -n;
                    // 焼いた光に入っていない細かな凹凸を、向きの違いの明暗で足す
                    light *= clamp(Around(n) / Around(g), 0.6, 1.6);
                #endif
                #if defined(_WET)
                    n = normalize(n + float3(ring.x, 0, ring.y));
                #endif
                rough = clamp(rough, 0.04, 1.0);
                half nv = saturate(dot(n, v)) + 1e-3;
                float3 r = reflect(-v, n);
                half3 f0 = lerp(0.04, albedo, metal);
                #if defined(_TABLE_REFLECTION) || defined(_WET)
                    // 床：浅い角度の映り込みは縦に長く伸びる。面の傾きを変えて 3 回引き、横のぼけは角度に応じて細くする
                    half al = rough * rough;
                    half3 along = normalize(v - n * dot(v, n) + 1e-4);
                    half thin = sqrt(rough * sqrt(al * max(nv, 0.12)));
                    float3 r1 = reflect(-v, normalize(n + along * al * 1.15)), r2 = reflect(-v, normalize(n - along * al * 1.15));
                    half4 e = RoomOnly(at, r, Lod(thin * 1.1)) * 0.46 + (RoomOnly(at, r1, Lod(thin * 1.25)) + RoomOnly(at, r2, Lod(thin * 1.25))) * 0.27;
                    half3 env = e.rgb;
                    UNITY_BRANCH if (e.a > 0.004) env += e.a * Sky(r, max(0, Lod(rough) - 0.6));
                #else
                    half3 env = Room(at, r, rough);
                #endif
                env *= Shade(light, g, rough) * (0.5 + 0.5 * moving);
                #if defined(_TABLE_REFLECTION)
                {
                    // 床に映る発明台：半径 1.60 m・高さ 0.94 m の筒に当たるかを式で求める
                    float a = max(1e-4, dot(r.xz, r.xz)), b = dot(i.positionWS.xz, r.xz), c = dot(i.positionWS.xz, i.positionWS.xz) - 1.60 * 1.60;
                    float disc = b * b - a * c;
                    if (disc > 0 && b < 0 && c > 0)
                    {
                        float t = (-b - sqrt(disc)) / a;
                        float3 q = i.positionWS + r * t;
                        float soft = 0.02 + t * rough * 0.35;
                        half cover = smoothstep(0.94 + soft, 0.94 - soft, q.y) * saturate(sqrt(disc / a) / (soft * 2 + 0.02));
                        half3 side = Unpack8(SAMPLE_TEXTURE2D_LOD(_TableSide, sampler_TableSide, float2(atan2(q.x, q.z) / 6.2831853, q.y / 0.94), log2(1 + soft * 109)).rgb);
                        env = lerp(env, side, cover);
                    }
                }
                #endif
                half3 col = albedo * (1 - metal) * light + env * Fresnel(f0, rough, nv);
                return half4(Finish(col, i.positionCS.xy), alpha);
            #endif
            }
            ENDHLSL
        }

        // 動く物（アーム）の影。部屋の動かない物は影を落とさない（焼いた光に入っている）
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float4 c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.p.xyz), TransformObjectToWorldNormal(v.n), _LightDirection));
            #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
            #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return c;
            }
            half4 Frag() : SV_Target { return 0; }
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct A { float4 p : POSITION; float2 uv : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = TransformObjectToHClip(v.p.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half Frag(V i) : SV_Target
            {
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.5);
            #endif
                return i.p.z;
            }
            ENDHLSL
        }
    }
}
