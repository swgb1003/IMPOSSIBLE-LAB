using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ImpossibleLab
{
    /// <summary>
    /// 押せる部品の手ごたえ：レイを当てたときに弱く、押したときに強く、そのコントローラーを振動させる。
    /// 押せない状態の部品では振動させない。マウス（Editor）のときは何もしない。
    /// </summary>
    public sealed class UiFeedback : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public const float HoverAmp = 0.12f, HoverSec = 0.02f, PressAmp = 0.35f, PressSec = 0.04f;
        Selectable _sel;

        void Awake() { _sel = GetComponent<Selectable>(); }

        bool Live => _sel == null || _sel.IsInteractable();

        public void OnPointerEnter(PointerEventData e) { if (Live) Pulse(e, HoverAmp, HoverSec); }
        public void OnPointerClick(PointerEventData e) { if (Live) Pulse(e, PressAmp, PressSec); }

        static void Pulse(PointerEventData e, float amp, float sec)
        {
            if (e is TrackedDeviceEventData td && td.interactor is XRBaseInputInteractor xi) xi.SendHapticImpulse(amp, sec);
        }
    }
}
