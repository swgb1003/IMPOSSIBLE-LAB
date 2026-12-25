using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab
{
    /// <summary>
    /// 部屋（研究所・実験場）の光。焼いた映り込み・まわりの光・色の仕上げと、部屋の形（D-104・D-105）。LabPhotoBuilder が作る。
    /// 動く物と試作品（Art/Shaders/PartSurface.hlsl）は、いる部屋の値をここから全体の値（_Photo*）として受け取り、部屋と同じ見え方になる。
    /// </summary>
    public sealed class PhotoEnvAsset : ScriptableObject
    {
        public Cubemap Cube, Sky;
        public Texture3D Lut;
        /// <summary>部屋の原点（ワールド）と、映り込みを写した場所（部屋の原点から）。</summary>
        public Vector3 At, Probe;
        /// <summary>箱形の部屋（実験場）か、円筒（研究所。Lo.x＝半径、Lo.y＝高さ）か。Hi.w は、奥のトンネルの中にいるときの奥の端。</summary>
        public bool Box;
        public Vector4 Lo, Hi;
        /// <summary>まわりの光（球面調和、RGB × 9）。部屋の焼いた光と同じ明るさ。</summary>
        public float[] Ambient = new float[27];
        /// <summary>色の仕上げ（明るい所をなだらかに抑える）が掛からない素材（文字・人の目など）に渡すときの明るさの割合。白が飛ばない強さにする。</summary>
        [Range(0.1f, 1f)] public float Plain = 0.62f;
        /// <summary>灯（動く物を照らす平行光）の、部屋の明るさでの強さ。</summary>
        public float KeyGain = 1.6f;

        static readonly int CubeId = Shader.PropertyToID("_PhotoCube"), SkyId = Shader.PropertyToID("_PhotoSky"), LutId = Shader.PropertyToID("_PhotoLut"),
            AtId = Shader.PropertyToID("_PhotoAt"), LoId = Shader.PropertyToID("_PhotoLo"), HiId = Shader.PropertyToID("_PhotoHi"), ProbeId = Shader.PropertyToID("_PhotoProbe"), GainId = Shader.PropertyToID("_PhotoGain");

        /// <summary>この部屋の光に切り替える。at：部屋の原点を置く所（省くと決まった場所）。</summary>
        public void Apply(Vector3? at = null)
        {
            var o = at ?? At;
            Shader.SetGlobalTexture(CubeId, Cube); Shader.SetGlobalTexture(SkyId, Sky); Shader.SetGlobalTexture(LutId, Lut);
            Shader.SetGlobalVector(AtId, new Vector4(o.x, o.y, o.z, Box ? 1f : 0f));
            Shader.SetGlobalVector(LoId, Lo); Shader.SetGlobalVector(HiId, Hi);
            Shader.SetGlobalVector(ProbeId, new Vector4(Probe.x, Probe.y, Probe.z, 1f));
            Shader.SetGlobalVector(GainId, new Vector4(1f / Plain, KeyGain, 0f, 0f));
            var sh = new SphericalHarmonicsL2();
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) sh[c, k] = Ambient[c * 9 + k] * Plain;
            RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = sh;
        }

        /// <summary>部屋の値を外す（URP のまわりの光で描く）。</summary>
        public static void Clear() => Shader.SetGlobalVector(ProbeId, Vector4.zero);
    }
}
