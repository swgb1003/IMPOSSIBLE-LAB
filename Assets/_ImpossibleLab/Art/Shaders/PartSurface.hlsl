// 部品・試作品・実験の道具・人の描き方（PartLit.shader＝不透明、PartClear.shader＝透ける物）。2026-12-24
//   ・まわりの光は、いる部屋（研究所／実験場）の焼いた光・映り込みを使い、部屋と同じ色の仕上げを掛ける。
//     部屋の値は PhotoLab が全体の値（_Photo*）で渡す。渡していないとき（_PhotoProbe.w = 0）は URP のまわりの光で描く。
//   ・表面の質感（_SURF）：樹脂の梨地・塗装のゆず肌・ヘアライン・布目など。1 枚＝16 cm の実寸で貼る（部品の大きさが違っても目の細かさは同じ）。
//     画像は ArtSource/textures/part_surfaces.py（RG＝面の傾き、B＝色の濃淡、A＝つや）
//   ・点の色の R：部品の中のすき間の陰り（ArtSource/cad/part_kit/to_fbx.py が計算して入れる。無い形は 1）
//   ・となりの部品との陰り（_IlabAO*、PartShading.cs）
#ifndef ILAB_PART_SURFACE
#define ILAB_PART_SURFACE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/_ImpossibleLab/Art/LabPhoto/PhotoEnv.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _EmissionColor;
    half _Smoothness, _Metallic, _BumpScale, _Cutoff, _OcclusionStrength;
    half _SurfBump, _SurfColor, _SurfGloss, _Cloth;
    float _SurfTile;
CBUFFER_END
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_SurfMap); SAMPLER(sampler_SurfMap);

// いる部屋（全体の値）
TEXTURECUBE(_PhotoCube); SAMPLER(sampler_PhotoCube);
TEXTURECUBE(_PhotoSky); SAMPLER(sampler_PhotoSky);
TEXTURE3D_HALF(_PhotoLut); SAMPLER(sampler_PhotoLut);
float4 _PhotoAt;        // xyz：部屋の原点、w：1＝箱形
float4 _PhotoLo;        // 箱の小さい側（円筒のときは x＝半径、y＝高さ）
float4 _PhotoHi;
float4 _PhotoProbe;     // xyz：映り込みを写した場所、w：1＝部屋の値がある
half4 _PhotoGain;       // x：まわりの光、y：灯（URP の明るさ → 部屋の明るさ）

// 隣の部品（部品自身の座標 → 隣の部品の箱の座標。拡大は含まない＝m 単位）
float4x4 _IlabAOBox[4];
float4 _IlabAOHalf[4];  // xyz：半分の大きさ（m）、w：形（0＝箱、1＝円柱。円柱は y が軸で、x が半径）
float4 _IlabAOParams;   // x：隣の数、y：陰りが届く距離（m）、z：強さ
// 一体の外装（ProductShell.cs）の合わせ目：x：高さ（部品の座標。拡大の前）、y：溝の幅の半分（m）、z：1＝あり
float4 _IlabSeam;

float IlabDistance(float3 p, float4 half)
{
    if (half.w > 0.5)
    {
        float2 d = abs(float2(length(p.xz), p.y)) - half.xy;
        return min(max(d.x, d.y), 0.0) + length(max(d, 0.0));
    }
    float3 q = abs(p) - half.xyz;
    return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0);
}

// 面から外へ 3 段の位置で、いちばん近い隣の部品までの距離を測る。近いほど暗い（式は PartAo.cs と同じ）
half IlabPartAO(float3 positionWS, half3 normalWS)
{
    int count = (int)_IlabAOParams.x;
    if (count <= 0) return 1.0;
    float reach = _IlabAOParams.y;
    float3 p = TransformWorldToObject(positionWS);
    float3 n = mul((float3x3)GetWorldToObjectMatrix(), (float3)normalWS);
    float occ = 0.0, weight = 1.0;
    [unroll] for (int j = 1; j <= 3; j++)
    {
        float h = reach * j / 3.0;
        float3 q = p + n * h;
        float d = 1e5;
        [unroll] for (int i = 0; i < 4; i++)
        {
            if (i < count) d = min(d, IlabDistance(mul(_IlabAOBox[i], float4(q, 1.0)).xyz, _IlabAOHalf[i]));
        }
        occ += clamp(h - d, 0.0, h) * weight;
        weight *= 0.6;
    }
    return (half)(1.0 - saturate(occ / (reach * 1.093)) * _IlabAOParams.z);
}

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD2;
    half2 aoFog : TEXCOORD3;
#if defined(_NORMALMAP)
    half4 tangentWS : TEXCOORD4;
#endif
#if defined(_SURF)
    float3 positionM : TEXCOORD5;           // 部品の座標（m。拡大ずみ）
    float3 normalM : TEXCOORD6;
    nointerpolation float3 size : TEXCOORD7;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings PartVert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
    o.aoFog = half2(v.color.r, ComputeFogFactor(o.positionCS.z));
#if defined(_NORMALMAP)
    o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
#endif
#if defined(_SURF)
    float4x4 m = GetObjectToWorldMatrix();
    o.size = max(1e-5, float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)));
    o.positionM = v.positionOS.xyz * o.size;
    o.normalM = v.normalOS / o.size;
#endif
    return o;
}

struct Look { half3 albedo; half metal, rough, alpha, ao; half3 n, emission; };

Look PartLook(Varyings i, bool front)
{
    Look s;
    half4 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    s.albedo = b.rgb * _BaseColor.rgb;
    s.alpha = b.a * _BaseColor.a;
#if defined(_ALPHATEST_ON)
    s.alpha = saturate((s.alpha - _Cutoff) / max(fwidth(s.alpha), 0.0001) + 0.5);
    clip(s.alpha - 0.01);
#endif
    half gloss = _Smoothness, groove = 0;
    s.metal = _Metallic;
    s.n = normalize(i.normalWS);
#if defined(_NORMALMAP)
    half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
    half3 bt = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;
    s.n = normalize(mul(nt, half3x3(i.tangentWS.xyz, bt, i.normalWS)));
#endif
#if defined(_SURF)
    // いちばん向いている面へ平らに貼る。横（u）はいつも水平なので、縦の筒ではヘアラインが胴を回る
    float3 nm = normalize(i.normalM), an = abs(nm), dx = ddx(i.positionM), dy = ddy(i.positionM);
    float2 uv, ux, uy; float3 tu, tv;
    if (an.y > an.x && an.y > an.z) { uv = i.positionM.xz; ux = dx.xz; uy = dy.xz; tu = float3(1, 0, 0); tv = float3(0, 0, 1); }
    else if (an.x > an.z) { uv = i.positionM.zy; ux = dx.zy; uy = dy.zy; tu = float3(0, 0, 1); tv = float3(0, 1, 0); }
    else { uv = i.positionM.xy; ux = dx.xy; uy = dy.xy; tu = float3(1, 0, 0); tv = float3(0, 1, 0); }
    half4 t = SAMPLE_TEXTURE2D_GRAD(_SurfMap, sampler_SurfMap, uv * _SurfTile + frac(i.size.xy * 7.31), ux * _SurfTile, uy * _SurfTile);
    float2 d = (t.rg * 2.0 - 1.0) * _SurfBump;
    s.n = normalize(mul((float3x3)GetObjectToWorldMatrix(), normalize(nm + tu * d.x + tv * d.y) / i.size));
    s.albedo *= lerp(1.0, t.b * 2.0, _SurfColor);
    gloss += (t.a * 2.0 - 1.0) * _SurfGloss;
    UNITY_BRANCH if (_IlabSeam.z > 0.5)
    {
        // 上下の外装の合わせ目：奥が暗い細い溝と、角の丸み
        float h = i.positionM.y - _IlabSeam.x * i.size.y, w = _IlabSeam.y, px = max(1e-6, length(float2(dx.y, dy.y)));
        half side = saturate(1.6 - 2.0 * an.y);
        groove = saturate((w - abs(h)) / px + 0.5) * saturate(2.0 * w / px) * side;
        half lip = saturate(1.0 - (abs(h) - w) / w) * saturate(w / px) * side * (1.0 - groove);
        s.n = normalize(s.n - normalize(mul((float3x3)GetObjectToWorldMatrix(), float3(0, 1, 0) / i.size)) * (sign(h) * lip * 0.7));
        s.albedo *= 1.0 - 0.9 * groove;
    }
#endif
    if (!front) s.n = -s.n;
    s.rough = clamp(1.0 - gloss, 0.045, 1.0);
    s.ao = lerp(1.0, i.aoFog.x, _OcclusionStrength) * IlabPartAO(i.positionWS, normalize(i.normalWS)) * (1.0 - 0.85 * groove);
#if defined(_EMISSION)
    s.emission = _EmissionColor.rgb;
#else
    s.emission = 0;
#endif
    return s;
}

// まわりの映り込み。部屋の中は位置で補正し、窓の外は向きだけで引く
half3 PartReflection(float3 positionWS, float3 r, half rough)
{
    if (_PhotoProbe.w < 0.5) return GlossyEnvironmentReflection((half3)r, positionWS, rough, 1.0h, float2(0, 0));
    float3 p = positionWS - _PhotoAt.xyz;
    float t = _PhotoAt.w > 0.5 ? RoomReachBox(p, r, _PhotoLo.xyz, _PhotoHi) : RoomReachRound(p, r, _PhotoLo.x, _PhotoLo.y);
    half lod = RoomLod(rough);
    half4 e = SAMPLE_TEXTURECUBE_LOD(_PhotoCube, sampler_PhotoCube, p + r * t - _PhotoProbe.xyz, lod);
    half3 c = Unpack8(e.rgb);
    UNITY_BRANCH if (e.a > 0.004) c += e.a * Unpack8(SAMPLE_TEXTURECUBE_LOD(_PhotoSky, sampler_PhotoSky, r, max(0, lod - 1)).rgb);
    return lerp(dot(c, half3(0.2126, 0.7152, 0.0722)), c, 0.6);     // 1 点から写した映り込みなので、近くの木の壁の色が金属に出すぎないようにする
}

half3 PartFinish(half3 c, float2 pix)
{
    if (_PhotoProbe.w < 0.5) return c;
    return PhotoFinish(TEXTURE3D_ARGS(_PhotoLut, sampler_PhotoLut), c, pix);
}

// 灯 1 つ分のつや（URP と同じ近似）
half PartSpecular(half3 n, half3 v, half3 l, half rough)
{
    float a = max(0.0078125, rough * rough), a2 = a * a;
    float3 h = SafeNormalize(float3(l) + float3(v));
    float nh = saturate(dot(float3(n), h)); half lh = saturate(dot(l, half3(h)));
    float d = nh * nh * (a2 - 1.0) + 1.00001;
    return min(100.0, a2 / (d * d * max(0.1, lh * lh) * (a * 4.0 + 2.0)));
}
#endif
