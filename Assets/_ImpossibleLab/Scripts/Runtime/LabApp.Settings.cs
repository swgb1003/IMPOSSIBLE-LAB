using System;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>設定（上の帯の「設定」から開く）。値は端末に覚えておく。</summary>
    public sealed partial class LabApp
    {
        /// <summary>パネルの大きさ（1 = 標準）。大きくすると、文字も図も同じ割合で大きく見える。</summary>
        public float PanelScale { get; private set; } = 1f;
        public static readonly float[] PanelScales = { 1f, 1.15f, 1.3f };
        public static readonly string[] PanelScaleNames = { "標準", "大きめ", "特大" };
        /// <summary>明滅する表示（改良案の区画など）を止めるか。</summary>
        public bool ReduceMotion { get; private set; }

        void InitSettings()
        {
            try
            {
                PanelScale = Mathf.Clamp(PlayerPrefs.GetFloat("ilab_panel_scale", 1f), PanelScales[0], PanelScales[PanelScales.Length - 1]);
                ReduceMotion = PlayerPrefs.GetInt("ilab_reduce_motion", 0) == 1;
                if (Fx != null) Fx.SoundOn = PlayerPrefs.GetInt("ilab_sound", 1) == 1;
            }
            catch (Exception) { }
            ApplyPanelScale();
            ConsolePulse.Still = ReduceMotion;
        }

        void ApplyPanelScale() { if (ConsoleRoot != null) ConsoleRoot.localScale = Vector3.one * PanelScale; }

        public void SetPanelScale(int index)
        {
            PanelScale = PanelScales[Mathf.Clamp(index, 0, PanelScales.Length - 1)];
            ApplyPanelScale();
            RecenterConsole(CurrentPlayerSpot); // 大きくしたぶん、右へ寄せ直す
            try { PlayerPrefs.SetFloat("ilab_panel_scale", PanelScale); PlayerPrefs.Save(); } catch (Exception) { }
            Notify();
        }

        public int PanelScaleIndex
        {
            get
            {
                int best = 0;
                for (int i = 1; i < PanelScales.Length; i++) if (Mathf.Abs(PanelScales[i] - PanelScale) < Mathf.Abs(PanelScales[best] - PanelScale)) best = i;
                return best;
            }
        }

        public bool SoundOn => Fx == null || Fx.SoundOn;

        public void ToggleSound()
        {
            if (Fx == null) return;
            Fx.SoundOn = !Fx.SoundOn;
            try { PlayerPrefs.SetInt("ilab_sound", Fx.SoundOn ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { }
            Notify();
        }

        public void ToggleReduceMotion()
        {
            ReduceMotion = !ReduceMotion;
            ConsolePulse.Still = ReduceMotion;
            try { PlayerPrefs.SetInt("ilab_reduce_motion", ReduceMotion ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { }
            Notify();
        }

        /// <summary>保存した発明の一覧を開けるか（上の帯のボタン）。</summary>
        public bool CanOpenGallery =>
            !Sm.Busy && (Sm.State == LabState.Editing || Sm.State == LabState.Saved || Sm.State == LabState.Drafting || Sm.State == LabState.Idle || Sm.State == LabState.Error);

        /// <summary>操作の説明（右手 A／B で高さ、下のバーで移動）を出す回数。慣れたら消す。</summary>
        public const int HintLaunches = 3;
        int _launchCount = -1;
        public bool ShowControlHint
        {
            get
            {
                if (_launchCount < 0)
                {
                    try
                    {
                        _launchCount = PlayerPrefs.GetInt("ilab_launches", 0) + 1;
                        PlayerPrefs.SetInt("ilab_launches", _launchCount); PlayerPrefs.Save();
                    }
                    catch (Exception) { _launchCount = 1; }
                }
                return _launchCount <= HintLaunches;
            }
        }
    }
}
