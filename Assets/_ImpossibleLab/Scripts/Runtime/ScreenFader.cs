using System.Collections;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>エリア移動時の暗転（VR酔い対策, 仕様3.2）。カメラ直前の板を不透明度で制御する。</summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        public Renderer Quad;
        public float Duration = 0.35f;
        MaterialPropertyBlock _mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public float Alpha { get; private set; }
        /// <summary>組み立ての仕上げで視界全体を光らせる色（BuildShow）。a が不透明度。暗転していないときだけ使う。</summary>
        public Color FlashColor { get; private set; }

        public void SetFlash(Color c) { FlashColor = c; Apply(Alpha); }

        void Awake() { _mpb = new MaterialPropertyBlock(); Apply(0f); }

        public IEnumerator FadeTo(float target)
        {
            float start = Alpha, t = 0f;
            if (Quad != null) Quad.enabled = true;
            while (t < Duration)
            {
                t += LabTime.Delta;
                Apply(Mathf.Lerp(start, target, t / Duration));
                yield return null;
            }
            Apply(target);
        }

        void Apply(float a)
        {
            Alpha = a;
            if (Quad == null) return;
            _mpb ??= new MaterialPropertyBlock();
            var c = a <= 0.001f && FlashColor.a > 0.001f ? FlashColor : new Color(0f, 0f, 0f, a);
            _mpb.SetColor(BaseColor, c);
            Quad.SetPropertyBlock(_mpb);
            Quad.enabled = c.a > 0.001f;
        }
    }
}
