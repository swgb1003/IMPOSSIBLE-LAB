using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 写真のような研究所の試作の形を、Quest で軽く描けるように取り込みのときに詰める（1 点 80 バイト前後 → 24〜44 バイト）。
    /// 位置だけを別の列に置く（Quest の GPU は、先に位置だけを読んで画面のどこに入るかを決めるため）。
    ///   列 0：位置 ／ 列 1：法線 snorm16×4、接線 snorm8×4、色 unorm8×4、金属と粗さ unorm8×4（TEXCOORD0）、画像の位置 float32×2（TEXCOORD1）、光の画像の位置 unorm16×2（TEXCOORD2）
    /// 使わないものは入れない。
    /// </summary>
    sealed class LabPhotoMeshes : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.Contains("/Art/LabPhoto/Models/") && !assetPath.Contains("/Art/RainPhoto/Models/")) return;
            bool props = assetPath.EndsWith("_Props.fbx");
            foreach (var f in root.GetComponentsInChildren<MeshFilter>()) Pack(f.sharedMesh, f.name, props);
        }

        static void Pack(Mesh m, string name, bool prop)
        {
            bool Is(params string[] a) { foreach (var x in a) if (name.StartsWith(x, System.StringComparison.Ordinal)) return true; return false; }
            bool paint = !prop && Is("paint"), tex = !prop && Is("floor", "concrete", "slabtop", "oak");
            bool color = prop || paint || Is("glow_"), tan = prop || tex, uv = prop || tex || Is("screen"), lm = paint || tex || Is("ceil");
            var p = m.vertices; var n = m.normals; var t = m.tangents; var c = m.colors32;
            var u0 = new List<Vector2>(); m.GetUVs(0, u0); var u1 = new List<Vector2>(); m.GetUVs(1, u1); var u2 = new List<Vector2>(); m.GetUVs(2, u2);
            var bounds = m.bounds;
            var d = new List<VertexAttributeDescriptor> { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4, 1) };
            if (tan) d.Add(new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4, 1));
            if (color) d.Add(new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1));
            if (paint) d.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4, 1));
            if (uv) d.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2, 1));
            if (lm) d.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm16, 2, 1));
            if (color && c.Length != p.Length || uv && u0.Count != p.Length || paint && u1.Count != p.Length || lm && u2.Count != p.Length || tan && t.Length != p.Length)
                throw new System.InvalidOperationException($"{name} に足りない情報があります（色 {c.Length}・画像 {u0.Count}・金属 {u1.Count}・光 {u2.Count}・接線 {t.Length} / {p.Length}）");
            var b = new List<byte>(p.Length * 32);
            void S16(float v) { short s = (short)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 32767); b.Add((byte)s); b.Add((byte)(s >> 8)); }
            void U16(float v) { ushort s = (ushort)Mathf.RoundToInt(Mathf.Clamp01(v) * 65535); b.Add((byte)s); b.Add((byte)(s >> 8)); }
            void S8(float v) => b.Add((byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 127));
            void U8(float v) => b.Add((byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255));
            for (int i = 0; i < p.Length; i++)
            {
                S16(n[i].x); S16(n[i].y); S16(n[i].z); S16(0);
                if (tan) { S8(t[i].x); S8(t[i].y); S8(t[i].z); S8(t[i].w); }
                if (color) { b.Add(c[i].r); b.Add(c[i].g); b.Add(c[i].b); b.Add(c[i].a); }
                if (paint) { U8(u1[i].x); U8(u1[i].y); U8(0); U8(0); }
                if (uv) { b.AddRange(System.BitConverter.GetBytes(u0[i].x)); b.AddRange(System.BitConverter.GetBytes(u0[i].y)); }
                if (lm) { U16(u2[i].x); U16(u2[i].y); }
            }
            m.SetVertexBufferParams(p.Length, d.ToArray());
            m.SetVertexBufferData(p, 0, 0, p.Length, 0);
            m.SetVertexBufferData(b.ToArray(), 0, 0, b.Count, 1);
            m.bounds = bounds;
        }
    }
}
