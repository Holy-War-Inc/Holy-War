using UnityEngine;

namespace HolyWar.Gameplay
{
    public sealed class FighterCamera
    {
        readonly FighterMotor motor;
        readonly Camera view;
        readonly bool thirdPerson;
        readonly Vector2 sensitivity;
        float pitch, height, lean, kick, shake;
        public float Yaw { get; private set; }

        public FighterCamera(FighterMotor motor, Camera view, bool thirdPerson)
        {
            this.motor = motor;
            this.view = view;
            this.thirdPerson = thirdPerson;
            sensitivity = new Vector2(Axis("X"), Axis("Y"));
            height = motor.EyeHeight;
            view.orthographic = false;
            view.fieldOfView = 68;
            view.nearClipPlane = .045f;
            Step(Vector2.zero, 0, 0);
        }

        static float Axis(string axis)
        {
            string key = "holywar.camera.";
            float scale = Mathf.Clamp(PlayerPrefs.GetFloat(key + "sensitivity" + axis, 1), .1f, 5f);
            return PlayerPrefs.GetInt(key + "invert" + axis) == 1 ? -scale : scale;
        }

        public void Recoil(float degrees) => kick = Mathf.Clamp(kick + degrees, 0, 12);
        public void Shake(float strength) => shake = Mathf.Clamp01(shake + strength);

        static Vector3 Sweep(Vector3 origin, Vector3 offset)
        {
            float length = offset.magnitude;
            if (length < .001f) return origin;
            var direction = offset / length;
            if (Physics.SphereCast(origin, .14f, direction, out var hit, length,
                    FighterMotor.WorldMask, QueryTriggerInteraction.Ignore))
                length = Mathf.Max(0, hit.distance - .025f);
            return origin + direction * length;
        }

        public void Step(Vector2 look, float leanTarget, float dt)
        {
            Yaw += look.x * sensitivity.x;
            pitch = Mathf.Clamp(pitch + look.y * sensitivity.y, -78, 78);
            height = Mathf.Lerp(height, motor.EyeHeight, 1 - Mathf.Exp(-14 * dt));
            lean = Mathf.MoveTowards(lean, leanTarget, dt * 8);
            kick = Mathf.MoveTowards(kick, 0, dt * 8);
            shake = Mathf.MoveTowards(shake, 0, dt * 2);
            float bob = motor.Sprinting ? Mathf.Sin(Time.time * 16) * .8f : 0;
            var rotation = Quaternion.Euler(pitch - kick + bob + shake * Mathf.Sin(Time.time * 36), Yaw, -lean * 9);
            var pivot = motor.transform.position + Vector3.up * Mathf.Min(height, motor.EyeHeight);
            if (height > motor.EyeHeight) pivot = Sweep(pivot, Vector3.up * (height - motor.EyeHeight));
            var eye = Sweep(pivot, Quaternion.Euler(0, Yaw, 0) * Vector3.right * (.3f * lean));
            if (thirdPerson) eye = Sweep(eye, rotation * new Vector3(.48f, .25f, -2.65f));
            view.transform.SetPositionAndRotation(eye, rotation);
        }
    }
}
