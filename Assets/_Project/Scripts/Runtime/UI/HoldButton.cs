using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Taksi.UI
{
    /// <summary>Basılı tutulduğu sürece Held = true (pedallar, direksiyon okları, korna).</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool Held { get; private set; }
        public event Action Pressed;
        public Graphic Visual;
        private Color _normal;
        private int _pointer = int.MinValue;

        private void Awake()
        {
            if (Visual == null) Visual = GetComponent<Graphic>();
            if (Visual != null) _normal = Visual.color;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            _pointer = e.pointerId;
            Held = true;
            if (Visual != null) Visual.color = _normal * new Color(0.75f, 0.75f, 0.75f, 1f) + new Color(0.15f, 0.12f, 0f, 0f);
            if (Pressed != null) Pressed();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            Release();
        }

        private void OnDisable() => Release();

        private void Release()
        {
            Held = false;
            _pointer = int.MinValue;
            if (Visual != null) Visual.color = _normal;
        }
    }
}
