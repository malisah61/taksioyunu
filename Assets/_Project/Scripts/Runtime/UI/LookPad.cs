using UnityEngine;
using UnityEngine.EventSystems;

namespace Taksi.UI
{
    /// <summary>Kokpitte parmakla etrafa bakma alanı.</summary>
    public sealed class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Vector2 Delta;      // bu karedeki sürükleme (piksel)
        public bool Held { get; private set; }
        private int _pointer = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            Held = true;
            _pointer = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            Delta += e.delta;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            Held = false;
            _pointer = int.MinValue;
        }

        private void OnDisable()
        {
            Held = false;
            _pointer = int.MinValue;
        }
    }
}
