using HolyWar.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class PracticeSession : MonoBehaviour
    {
        public RangeGround ground;
        public CharacterController walker;
        public Transform[] targets;
        Camera view;
        FighterInput input;
        FighterCamera rig;
        FighterMotor motor;
        PracticeGrenade grenade;
        VisualElement root, field, panel;
        Label hint;
        Button tool, damage, exit;
        int action, hits;
        float[] showAt;
        static readonly string[] Actions = {"Мишени", "Граната"};
        static readonly string[] Surfaces = {"луг", "дорога", "песок", "брод", "скала"};
        string feedback;
        SurfaceKind previous;
        bool leaving;

        void OnEnable()
        {
            view = Camera.main;
            if (motor == null)
            {
                var feet = walker.transform.position + Vector3.up * ((walker.center.y - walker.height * .5f) * walker.transform.lossyScale.y);
                walker.enabled = false;
                motor = FighterMotor.Create(walker.transform, feet, MatchConfig.ThirdPerson);
                walker = motor.Body;
            }
            rig = new FighterCamera(motor, view, MatchConfig.ThirdPerson);
            grenade = PracticeGrenade.Create(transform, ground);
            grenade.Exploded += OnGrenadeExploded;
            showAt = new float[targets.Length];
            root = GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("match-document");
            panel = root.Q("practice");
            field = root.Q("field");
            tool = root.Q<Button>("tool");
            damage = root.Q<Button>("damage");
            exit = root.Q<Button>("exit");
            hint = root.Q<Label>("hint");
            tool.clicked += Cycle;
            damage.clicked += ToggleGround;
            exit.clicked += Leave;
            input = new FighterInput(field, Press, ChangeStance);
            tool.text = Actions[action];
            field.Q<Button>("stance").text = motor.StanceName;
            RefreshHint("Движение слева / WASD · Обзор перетаскиванием · Коснитесь мишени.");
        }

        void OnDisable()
        {
            grenade.Exploded -= OnGrenadeExploded;
            Destroy(grenade.gameObject);
            tool.clicked -= Cycle;
            damage.clicked -= ToggleGround;
            exit.clicked -= Leave;
            input.Dispose();
        }

        void Cycle()
        {
            action = (action + 1) % Actions.Length;
            tool.text = "Действие · " + Actions[action];
            field.Q<Button>("fire").text = action == 0 ? "Огонь" : "Бросок";
            RefreshHint(action == 0 ? "Нажмите на полосатую мишень." : "Коснитесь точки броска или нажмите «Бросок».");
        }

        void ToggleGround()
        {
            ground.optionalDamage = !ground.optionalDamage;
            damage.text = "Мягкий грунт · " + (ground.optionalDamage ? "вкл." : "выкл.");
            RefreshHint("Между жёлтыми столбиками воронки возможны и при выключенном мягком грунте.");
        }

        void ChangeStance()
        {
            motor.CycleStance();
            field.Q<Button>("stance").text = motor.StanceName;
        }

        void Press(Vector2 viewport)
        {
            var ray = view.ViewportPointToRay(viewport);
            bool hitSurface = Physics.Raycast(ray, out var hit, 200, FighterMotor.WorldMask, QueryTriggerInteraction.Ignore);
            if (action == 1)
            {
                Vector3 origin = walker.transform.position + Vector3.up * (motor.EyeHeight * .75f)
                    + walker.transform.right * .22f + walker.transform.forward * .32f;
                if (grenade.TryThrow(origin, hitSurface ? hit.point : ray.GetPoint(200)))
                    RefreshHint("Граната в полёте.");
                return;
            }
            if (!hitSurface) return;
            rig.Recoil(1);
            for (int i = 0; i < targets.Length; i++)
            {
                if (!hit.transform.IsChildOf(targets[i])) continue;
                targets[i].gameObject.SetActive(false);
                showAt[i] = Time.time + 1.5f;
                hits++;
                RefreshHint("Попадание!");
                return;
            }
            RefreshHint("Мимо.");
        }

        void OnGrenadeExploded(Vector3 position, bool crater)
        {
            float distance = Vector3.Distance(position, walker.transform.position);
            rig.Shake(.12f * Mathf.Clamp01(1 - distance / 12f));
            if (action == 1) RefreshHint(crater ? "На грунте осталась неглубокая воронка." : "Взрыв без воронки.");
        }

        void RefreshHint(string message)
        {
            feedback = message;
            previous = RangeGround.Surface(walker.transform.position);
            hint.text = $"{Surfaces[(int)previous]}   ·   Попадания {hits}   ·   {feedback}";
        }

        void LateUpdate()
        {
            Rect bounds = field.worldBound;
            if (!(bounds.width > 0 && bounds.height > 0)) return;
            Rect safe = Screen.safeArea;
            panel.style.paddingLeft = safe.xMin * root.layout.width / Screen.width;
            panel.style.paddingRight = (Screen.width-safe.xMax) * root.layout.width / Screen.width;
            panel.style.paddingTop = (Screen.height-safe.yMax) * root.layout.height / Screen.height;
            panel.style.paddingBottom = safe.yMin * root.layout.height / Screen.height;
            view.rect = new Rect(bounds.x / root.layout.width, 1-bounds.yMax/root.layout.height, bounds.width/root.layout.width, bounds.height/root.layout.height);
            input.Read(out var move, out var look, out bool sprint, out int lean);
            rig.Step(look, lean, Time.deltaTime);
            var surface = RangeGround.Surface(walker.transform.position);
            motor.Step(move * Mathf.Clamp01(RangeGround.WalkingSpeed(surface) / 4f), rig.Yaw, sprint, lean != 0, Time.deltaTime);
            if (surface != previous) RefreshHint(feedback);
            for (int i = 0; i < targets.Length; i++)
                if (!targets[i].gameObject.activeSelf && Time.time >= showAt[i]) targets[i].gameObject.SetActive(true);
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}
