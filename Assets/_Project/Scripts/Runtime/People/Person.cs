using UnityEngine;

namespace Taksi.People
{
    public enum PersonPose { Idle, Walk, Wave, Sit, Run }

    /// <summary>Kemikleri kodla oynatır: yürüme, el sallama, oturma.</summary>
    public sealed class Person : MonoBehaviour
    {
        public PersonPose Pose = PersonPose.Idle;
        public float WalkSpeed = 1.3f;
        private Transform[] _b;
        private float _phase;
        private Renderer _renderer;

        public void Init(Transform[] bones, Renderer r)
        {
            _b = bones;
            _renderer = r;
            _phase = Random.value * 10f;
        }

        public void SetVisible(bool v)
        {
            if (_renderer != null) _renderer.enabled = v;
        }

        private void LateUpdate()
        {
            if (_b == null) return;
            float dt = Time.deltaTime;
            float swing = 0f, arm = 0f, bob = 0f;
            Quaternion armR = Quaternion.identity, armL = Quaternion.identity, legL = Quaternion.identity, legR = Quaternion.identity;
            Quaternion spine = Quaternion.identity, head = Quaternion.identity;
            switch (Pose)
            {
                case PersonPose.Walk:
                case PersonPose.Run:
                {
                    float rate = (Pose == PersonPose.Run ? 2.2f : 1f) * WalkSpeed * 3.2f;
                    _phase += dt * rate;
                    float amp = Pose == PersonPose.Run ? 42f : 28f;
                    swing = Mathf.Sin(_phase) * amp;
                    arm = -Mathf.Sin(_phase) * amp * 0.8f;
                    bob = Mathf.Abs(Mathf.Cos(_phase)) * 0.04f;
                    legL = Quaternion.Euler(swing, 0f, 0f);
                    legR = Quaternion.Euler(-swing, 0f, 0f);
                    armL = Quaternion.Euler(arm, 0f, 3f);
                    armR = Quaternion.Euler(-arm, 0f, -3f);
                    spine = Quaternion.Euler(Pose == PersonPose.Run ? 10f : 2f, Mathf.Sin(_phase) * 4f, 0f);
                    break;
                }
                case PersonPose.Wave:
                {
                    _phase += dt * 6f;
                    // sağ kol havada sallanır
                    armR = Quaternion.Euler(0f, 0f, 150f + Mathf.Sin(_phase) * 18f);
                    armL = Quaternion.Euler(4f, 0f, 4f);
                    head = Quaternion.Euler(-4f, 0f, Mathf.Sin(_phase * 0.5f) * 4f);
                    break;
                }
                case PersonPose.Sit:
                {
                    legL = Quaternion.Euler(-82f, 0f, 2f);
                    legR = Quaternion.Euler(-82f, 0f, -2f);
                    armL = Quaternion.Euler(-35f, 0f, 6f);
                    armR = Quaternion.Euler(-35f, 0f, -6f);
                    break;
                }
                default:
                {
                    _phase += dt;
                    float breathe = Mathf.Sin(_phase * 1.6f) * 1.5f;
                    armL = Quaternion.Euler(breathe, 0f, 4f);
                    armR = Quaternion.Euler(-breathe, 0f, -4f);
                    head = Quaternion.Euler(0f, Mathf.Sin(_phase * 0.35f) * 25f, 0f);
                    break;
                }
            }
            _b[0].localPosition = new Vector3(0f, 0.95f + bob, 0f);
            _b[1].localRotation = spine;
            _b[2].localRotation = head;
            _b[3].localRotation = armL;
            _b[4].localRotation = armR;
            _b[5].localRotation = legL;
            _b[6].localRotation = legR;
        }
    }
}
