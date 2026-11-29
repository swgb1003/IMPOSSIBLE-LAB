using System;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 初めての人への案内。最初の起動のときだけ、雨具を例に「選ぶ → 設計させる → 承認 → 実験 → 結果を見る」を、
    /// 次に押すボタンを示しながら順に進める。いつでも飛ばせて、設定からもう一度見られる。
    /// 段階 0〜3 は指示の画面の中（ようこそ・押す練習・例を選ぶ・設計させる）、4 からは画面の移り変わりに合わせて出す。
    /// </summary>
    public sealed partial class LabApp
    {
        /// <summary>案内の段階（-1 なら出さない）。</summary>
        public int GuideStep { get; private set; } = -1;
        public bool GuideActive => GuideStep >= 0;
        public const int GuideDraftSteps = 4;

        void InitGuide(bool verify)
        {
            if (verify) return; // 自動の確かめでは、必要なときだけ RestartGuide で出す
            try { if (PlayerPrefs.GetInt("ilab_guide_done", 0) == 0) GuideStep = 0; } catch (Exception) { }
        }

        public void GuideNext() { if (GuideStep < 0) return; GuideStep++; Notify(); }

        public void EndGuide()
        {
            GuideStep = -1;
            try { PlayerPrefs.SetInt("ilab_guide_done", 1); PlayerPrefs.Save(); } catch (Exception) { }
            Notify();
        }

        /// <summary>設定の「案内をもう一度見る」。指示の画面から始める（作業中の発明は、保存の確認を出してから離れる）。</summary>
        public void RestartGuide()
        {
            GuideStep = 0;
            if (Sm.State == LabState.Editing || Sm.State == LabState.Saved || Sm.State == LabState.Gallery) NewInvention();
            Notify();
        }

        /// <summary>例を選んだ・送ったときに、指示の画面の中の段階を進める。</summary>
        void GuideOnPick() { if (GuideStep >= 0 && GuideStep <= 2) { GuideStep = 3; Notify(); } }
        void GuideOnSubmit() { if (GuideStep >= 0 && GuideStep < GuideDraftSteps) GuideStep = GuideDraftSteps; }

        /// <summary>保存や一覧まで進んだら案内を終える。</summary>
        void GuideOnState(LabState to)
        {
            if (GuideStep >= GuideDraftSteps && (to == LabState.Saved || to == LabState.Gallery)) EndGuide();
        }
    }
}
