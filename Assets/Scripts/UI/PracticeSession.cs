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
            RefreshHint(action == 0 ? "Нажмите на полосатую мишень." : "Коснитесь грунта, чтобы проверить воронку.");
        }

        void ToggleGround()
        {
            ground.optionalDamage = !ground.optionalDamage;
            damage.text = "Мягкий грунт · " + (ground.optionalDamage ? "вкл." : "выкл.");
            RefreshHint("Участок в жёлтых столбиках всегда разрушается.");
        }

        void ChangeStance()
        {
            motor.CycleStance();
            field.Q<Button>("stance").text = motor.StanceName;
        }

        void Press(Vector2 viewport)
        {
            var ray = view.ViewportPointToRay(viewport);
            if (!Physics.Raycast(ray, out var hit, 200, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (action == 1) RefreshHint(hit.collider.GetComponent<RangeGround>() && ground.ApplyImpact(hit.point)
                ? "Воронка образована." : "Здесь грунт сохраняет форму.");
            if (action != 0) { rig.Shake(.25f); return; }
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
