using UnityEngine;

namespace HolyWar.Gameplay
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FighterMotor : MonoBehaviour
    {
        static readonly float[] Heights = { 1.8f, 1.12f, .65f };
        static readonly float[] Speeds = { 3.6f, 2f, 1f };
        public const int WorldMask = Physics.DefaultRaycastLayers;
        public CharacterController Body { get; private set; }
        public int Stance { get; private set; }
        public bool Sprinting { get; private set; }
        public float EyeHeight => Body.height - .14f;
        public string StanceName => Stance switch { 0 => "Стоя", 1 => "Сидя", _ => "Лёжа" };
        Transform model;
        float fallSpeed;

        public static FighterMotor Create(Transform visual, Vector3 feet, bool thirdPerson)
        {
            var root = new GameObject(visual.name);
            root.transform.SetParent(visual.parent, false);
            root.transform.position = feet;
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            var motor = root.AddComponent<FighterMotor>();
            motor.Body = root.GetComponent<CharacterController>();
            motor.Body.includeLayers = WorldMask;
            motor.Body.radius = .30f;
            motor.Body.stepOffset = .22f;
            motor.Body.skinWidth = .03f;
            motor.model = visual;
            visual.name = "Модель";
            visual.SetParent(root.transform, false);
            visual.GetComponent<Renderer>().enabled = thirdPerson;
            motor.ApplyHeight();
            return motor;
        }

        void ApplyHeight()
        {
            float h = Heights[Stance];
            Body.height = h;
            Body.center = Vector3.up * (h * .5f);
            model.localPosition = Body.center;
            model.localScale = new Vector3(.65f, h * .5f, Stance == 2 ? 1.1f : .65f);
        }

        public void CycleStance()
        {
            int next = (Stance + 1) % Heights.Length;
            float height = Heights[next];
            var feet = transform.position;
            // Check only the space the capsule gains above its current head.
            if (height > Body.height && Physics.SphereCast(feet + Vector3.up * (Body.height - Body.radius),
                    Body.radius, Vector3.up, out _, height - Body.height, WorldMask, QueryTriggerInteraction.Ignore)) return;
            Stance = next;
            ApplyHeight();
        }

        public void Step(Vector2 input, float yaw, bool sprint, bool busy, float dt)
        {
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            Sprinting = sprint && !busy && Stance == 0 && input.y > .1f;
            float speed = Sprinting ? 6f : Speeds[Stance];
            Vector3 motion = transform.TransformDirection(new Vector3(input.x, 0, input.y)) * speed;
            fallSpeed = Body.isGrounded ? -2f : Mathf.Max(-35f, fallSpeed + Physics.gravity.y * dt);
            motion.y = fallSpeed;
            Body.Move(motion * dt);
        }
    }
}
