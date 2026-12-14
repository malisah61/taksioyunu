using Taksi.UI;
using UnityEngine;

namespace Taksi.Gameplay
{
    /// <summary>Klavye + dokunmatik + eğim girdilerini birleştirir.</summary>
    public sealed class PlayerInput
    {
        public float Throttle, Brake, Steer;
        public bool Handbrake, Horn;
        public bool TiltSteering;
        public float Sensitivity = 1f;
        private float _steer;

        public void Update(Controls ui, float dt)
        {
            float kbThrottle = 0f, kbBrake = 0f, kbSteer = 0f;
            bool kbHand = false, kbHorn = false;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) kbThrottle = 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) kbBrake = 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) kbSteer -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) kbSteer += 1f;
            if (Input.GetKey(KeyCode.Space)) kbHand = true;
            if (Input.GetKey(KeyCode.H)) kbHorn = true;

            float uiThrottle = 0f, uiBrake = 0f, uiSteer = 0f;
            bool uiHand = false, uiHorn = false;
            if (ui != null)
            {
                if (ui.Gas != null && ui.Gas.Held) uiThrottle = 1f;
                if (ui.Brake != null && ui.Brake.Held) uiBrake = 1f;
                if (ui.Left != null && ui.Left.Held) uiSteer -= 1f;
                if (ui.Right != null && ui.Right.Held) uiSteer += 1f;
                uiHand = ui.Handbrake != null && ui.Handbrake.Held;
                uiHorn = ui.Horn != null && ui.Horn.Held;
            }

            Throttle = Mathf.Max(kbThrottle, uiThrottle);
            Brake = Mathf.Max(kbBrake, uiBrake);
            Handbrake = kbHand || uiHand;
            Horn = kbHorn || uiHorn;

            float target = Mathf.Clamp(kbSteer + uiSteer, -1f, 1f);
            if (TiltSteering && Mathf.Abs(target) < 0.01f)
            {
                float tilt = Input.acceleration.x * 2.2f * Sensitivity;
                if (Mathf.Abs(tilt) < 0.06f) tilt = 0f;
                _steer = Mathf.Clamp(tilt, -1f, 1f);
            }
            else
            {
                float rate = (Mathf.Abs(target) < 0.01f ? 5f : 3.2f) * Sensitivity;
                _steer = Mathf.MoveTowards(_steer, target, rate * dt);
            }
            Steer = _steer;
        }
    }
}
