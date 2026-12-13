// Bevelsmith: gives a button, tab or toggle label its kit text colour for each state (normal, hover, pressed,
// disabled). Put it on the same object as the Selectable (Button, Toggle ...). The prefabs have it already, with
// the colours of the kit baked in.
#if BEVELSMITH_UGUI && BEVELSMITH_TMP
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bevelsmith
{
    [ExecuteAlways]
    public class BevelsmithTextColors : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public TMP_Text label;
        public Color normal = Color.white, hover = Color.white, pressed = Color.white, disabled = Color.gray;
        /// <summary>Optional: the colour while a Toggle on this object is on (tabs: the selected tab's own art needs its own colour).</summary>
        public bool hasOn;
        public Color on = Color.white;

        bool over, down, selected;
        Selectable selectable;
        Toggle toggle;

        void OnEnable() { selectable = GetComponent<Selectable>(); toggle = GetComponent<Toggle>(); Refresh(); }
        void OnDisable() { over = down = selected = false; Refresh(); }
        void Update() { Refresh(); }

        public void OnPointerEnter(PointerEventData e) { over = true; Refresh(); }
        public void OnPointerExit(PointerEventData e) { over = false; down = false; Refresh(); }
        public void OnPointerDown(PointerEventData e) { down = true; Refresh(); }
        public void OnPointerUp(PointerEventData e) { down = false; Refresh(); }
        public void OnSelect(BaseEventData e) { selected = true; Refresh(); }
        public void OnDeselect(BaseEventData e) { selected = false; Refresh(); }

        /// <summary>The colour for the current state.</summary>
        public Color Current()
        {
            if (selectable != null && !selectable.IsInteractable()) return disabled;
            if (hasOn && toggle != null && toggle.isOn) return on;
            if (down) return pressed;
            return over || selected ? hover : normal;
        }

        void Refresh()
        {
            if (label == null) return;
            Color c = Current();
            if (label.color != c) label.color = c;
        }
    }
}
#endif
