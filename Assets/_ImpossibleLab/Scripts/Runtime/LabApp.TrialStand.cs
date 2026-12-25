using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 試用で、あなたの前に置いた発明の「使う場所」を見せる小物（見た目だけ。当たり判定なし・実験の計算には使わない）。
    /// 机の高さに置く発明の下には机、くっつける発明の後ろには壁の板、天井から吊る発明の上には枠と天井の板を出す。
    /// （2026-12-07 利用者と確認：卓上の扇風機や掃除機が宙に浮いて見え、実物らしく見えなかった）
    /// </summary>
    public sealed partial class LabApp
    {
        Transform _trialStand;

        /// <summary>試用で出している小物（無ければ null）。</summary>
        public Transform TrialStand => _trialStand;

        /// <summary>試用の小物の種類（確かめ用）："desk"・"wall"・"frame"、出していなければ null。</summary>
        public string TrialStandKind { get; private set; }

        /// <summary>
        /// 置いた発明に合わせて小物を出す（desk＝設置する発明を机の高さに置いた、carried＝手に持つ・体に付ける発明を机の高さに置いた、
        /// real＝部品を実際の高さに置いた、overhead＝天井から吊った）。
        /// </summary>
        void PlaceTrialStand(bool desk, bool carried, bool real, bool overhead)
        {
            ClearTrialStand();
            if (View == null || View.Dna == null) return;
            var attach = View.Dna.FindBehavior("attach");
            // くっつける部品が底にある発明（吸盤で机に付けるなど）は机、そのほかは後ろの壁に付けて見せる
            bool wall = attach != null && (desk || real) && !AttachesUnderneath(attach);
            string kind = overhead ? "frame" : wall ? "wall" : desk || carried ? "desk" : null;
            if (kind == null) return;
            var lb = LocalBounds(View.transform);
            if (!lb.HasValue) return;
            var b = lb.Value;
            float floorY = WorkshopPlayerSpot != null ? WorkshopPlayerSpot.position.y : 0f;
            var vp = View.transform.position;
            // 小物の座標：発明と同じ向き（前＝あなた）で、原点は発明の原点の真下の床。発明は水平に回っているだけなので高さはそのまま足せる
            _trialStand = new GameObject("TrialStand").transform;
            _trialStand.SetPositionAndRotation(new Vector3(vp.x, floorY, vp.z), Quaternion.Euler(0f, View.transform.eulerAngles.y, 0f));
            TrialStandKind = kind;
            float lift = vp.y - floorY, bottom = lift + b.min.y, top = lift + b.max.y;
            float cx = b.center.x, cz = b.center.z;
            var white = Assets != null ? Assets.RobotWhite : null;
            var dark = Assets != null ? Assets.DarkMetal : null;

            if (kind == "desk")
            {
                // 研究室の作業台と同じ作り（白い天板・黒い板の脚・奥の幕板）。天板の上面が発明のいちばん下
                float w = DeskWidth(b.size.x), d = DeskDepth(b.size.z);
                const float t = 0.04f;
                StandBox(white, new Vector3(cx, bottom - t * 0.5f, cz), new Vector3(w, t, d));
                float legH = bottom - t;
                foreach (float s in new[] { -1f, 1f })
                    StandBox(dark, new Vector3(cx + s * (w * 0.5f - 0.05f), legH * 0.5f, cz), new Vector3(0.04f, legH, d - 0.08f));
                StandBox(dark, new Vector3(cx, legH - 0.17f, cz - d * 0.5f + 0.08f), new Vector3(w - 0.14f, 0.3f, 0.02f));
            }
            else if (kind == "wall")
            {
                // 発明の背中（−Z）に接する壁の板と、倒れないための台
                float w = Mathf.Clamp(b.size.x + 0.4f, 0.6f, 1.6f), h = Mathf.Max(top + 0.35f, 1.2f);
                const float t = 0.03f;
                float z = b.min.z - t * 0.5f;
                StandBox(white, new Vector3(cx, h * 0.5f, z), new Vector3(w, h, t));
                StandBox(dark, new Vector3(cx, 0.04f, z), new Vector3(w, 0.08f, 0.32f));
            }
            else
            {
                // 天井の板（下の面が吊る高さ）と、それを支える左右の柱
                float w = FrameWidth(b.size.x), d = Mathf.Clamp(b.size.z + 0.4f, 0.6f, 2.4f);
                const float t = 0.04f;
                StandBox(white, new Vector3(cx, top + t * 0.5f, cz), new Vector3(w, t, d));
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = cx + s * (w * 0.5f + 0.03f);
                    StandBox(dark, new Vector3(x, (top + t) * 0.5f, cz), new Vector3(0.06f, top + t, 0.06f));
                    StandBox(dark, new Vector3(x, 0.01f, cz), new Vector3(0.12f, 0.02f, Mathf.Min(d, 0.5f)));
                }
            }
        }

        static float DeskWidth(float item) => Mathf.Clamp(item + 0.3f, 0.6f, 2.0f);
        static float FrameWidth(float item) => Mathf.Clamp(item + 0.5f, 0.8f, 2.4f);
        static float DeskDepth(float item) => Mathf.Clamp(item + 0.25f, 0.45f, 1.4f);

        void StandBox(Material mat, Vector3 localCenter, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = "StandPart";
            go.transform.SetParent(_trialStand, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void ClearTrialStand()
        {
            if (_trialStand != null) Destroy(_trialStand.gameObject);
            _trialStand = null;
            TrialStandKind = null;
        }

        /// <summary>くっつける部品が発明の底（下から 2 割まで）にあり、背中側ではないか。</summary>
        bool AttachesUnderneath(BehaviorSpec attach)
        {
            if (string.IsNullOrEmpty(attach.TargetPart) || !View.Parts.TryGetValue(attach.TargetPart, out var part)) return false;
            var all = LocalBounds(View.transform);
            var mine = LocalBounds(part, View.transform);
            if (!all.HasValue || !mine.HasValue) return false;
            var a = all.Value; var p = mine.Value;
            float fromBottom = (p.center.y - a.min.y) / Mathf.Max(a.size.y, 1e-4f);
            float fromBack = (p.center.z - a.min.z) / Mathf.Max(a.size.z, 1e-4f);
            return fromBottom < 0.2f && fromBack > 0.2f;
        }

        static Bounds? LocalBounds(Transform root) => LocalBounds(root, root);

        /// <summary>of の下の見た目（メッシュだけ）を、frame の座標で囲む箱。</summary>
        static Bounds? LocalBounds(Transform of, Transform frame)
        {
            Bounds? all = null;
            var inv = frame.worldToLocalMatrix;
            foreach (var r in of.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                var lb = r.localBounds;
                var m = inv * r.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = m.MultiplyPoint3x4(c);
                    if (all.HasValue) { var x = all.Value; x.Encapsulate(p); all = x; }
                    else all = new Bounds(p, Vector3.zero);
                }
            }
            return all;
        }
    }
}
