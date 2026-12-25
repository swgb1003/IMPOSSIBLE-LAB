// 写真のような部屋の光の引き方と色の仕上げ（2026-12-24）。部屋（LabPhoto.shader）と、動く物・試作品（Art/Shaders/PartSurface.hlsl）が同じ式を使う。
//   光と映り込みの画像は x = sqrt(L / (1 + L)) で 8 bit に詰めてある。
//   部屋の形は 2 つ：研究所＝円筒（半径 ROOM_R、高さ ROOM_H）、実験場＝箱（lo〜hi。hi.w はトンネルの中にいるときの奥の端）
#ifndef ILAB_PHOTO_ENV
#define ILAB_PHOTO_ENV

half3 Unpack8(half3 x) { half3 q = x * x; return q / max(1.0 / 255.0, 1.0 - q); }

// 計算画（Blender の AgX）と同じ色の仕上げ。広い面の色の段を消すため、ごく弱い粒を足す
half3 PhotoFinish(TEXTURE3D_HALF(lut), SAMPLER(samplerLut), half3 c, float2 pix)
{
    half n = frac(52.9829189 * frac(dot(pix, float2(0.06711056, 0.00583715))));
    c *= 1.0 + (n - 0.5) * 0.012;
    half3 t = (log2(max(c, 0.0) + 0.0009765625) + 10.0) / 16.0;
    return SAMPLE_TEXTURE3D_LOD(lut, samplerLut, saturate(t) * (31.0 / 32.0) + 0.5 / 32.0, 0).rgb;
}

// 部屋の壁・床・天井に当たるまでの長さ（p は部屋の原点からの位置）
float RoomReachRound(float3 p, float3 r, float radius, float top)
{
    float a = max(1e-4, dot(r.xz, r.xz)), b = dot(p.xz, r.xz), c = dot(p.xz, p.xz) - radius * radius;
    float t = (-b + sqrt(max(0.0, b * b - a * c))) / a;
    float h = ((r.y > 0 ? top : 0.0) - p.y) / (abs(r.y) < 1e-4 ? 1e-4 : r.y);
    return max(0.05, h > 0 ? min(t, h) : t);
}

float RoomReachBox(float3 p, float3 r, float3 lo, float4 hi)
{
    float back = lerp(hi.z, hi.w, smoothstep(hi.z - 3.0, hi.z, p.z));
    float3 wall = float3(r.x > 0 ? hi.x : lo.x, r.y > 0 ? hi.y : lo.y, r.z > 0 ? back : lo.z);
    float3 t = (wall - p) / (abs(r) < 1e-4 ? 1e-4 : r);
    return max(0.05, min(t.x, min(t.y, t.z)));
}

half RoomLod(half rough) { return rough * (1.7 - 0.7 * rough) * 6.0; }

// 映り込みの色と強さ（Karis の近似）
half3 PhotoFresnel(half3 f0, half rough, half nv)
{
    half4 r = rough * half4(-1, -0.0275, -0.572, 0.022) + half4(1, 0.0425, 1.04, -0.04);
    half a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    half2 ab = half2(-1.04, 1.04) * a + r.zw;
    return f0 * ab.x + ab.y;
}
#endif
