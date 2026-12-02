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
        Vector3 destination;
        VisualElement root, field, panel;
        Terrain terrain;
        Label hint;
        Button tool, damage, exit;
        int action, hits;
        float[] showAt;
        static readonly string[] Actions = {"Ходьба", "Мишени", "Граната"};
        static readonly string[] Surfaces = {"луг", "дорога", "песок", "брод", "скала"};
        string feedback;
        SurfaceKind previous;
        bool leaving;

        void OnEnable()
        {
            view = Camera.main;
            destination = walker.transform.position;
            showAt = new float[targets.Length];
            root = GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("match-document");
            panel = root.Q("practice");
            terrain = ground.GetComponent<Terrain>();
            field = root.Q("field");
            tool = root.Q<Button>("tool");
            damage = root.Q<Button>("damage");
            exit = root.Q<Button>("exit");
            hint = root.Q<Label>("hint");
            tool.clicked += Cycle;
            damage.clicked += ToggleGround;
            exit.clicked += Leave;
            field.RegisterCallback<PointerDownEvent>(Press);
            RefreshHint("Коснитесь земли. Дорога ведёт к мишеням, жёлтые столбики отмечают постоянный участок воронок.");
        }

        void OnDisable()
        {
            tool.clicked -= Cycle;
            damage.clicked -= ToggleGround;
            exit.clicked -= Leave;
            field.UnregisterCallback<PointerDownEvent>(Press);
        }

        void Cycle()
        {
            action = (action + 1) % Actions.Length;
            tool.text = "Действие · " + Actions[action];
            RefreshHint(action switch { 1 => "Нажмите на полосатую мишень.", 2 => "Коснитесь грунта, чтобы проверить воронку.", _ => "Коснитесь точки для движения." });
        }

        void ToggleGround()
        {
            ground.optionalDamage = !ground.optionalDamage;
            damage.text = "Мягкий грунт · " + (ground.optionalDamage ? "вкл." : "выкл.");
            RefreshHint("Участок в жёлтых столбиках всегда разрушается.");
        }

        void Press(PointerDownEvent e)
        {
            if (e.button != 0) return;
            var local = field.WorldToLocal(e.position);
            var ray = view.ViewportPointToRay(new Vector2(local.x / field.layout.width, 1-local.y / field.layout.height));
            if (!Physics.Raycast(ray, out var hit, 200, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (action == 0) destination = hit.point;
            if (action == 2) RefreshHint(hit.collider.GetComponent<RangeGround>() && ground.ApplyImpact(hit.point)
                ? "Воронка образована." : "Здесь грунт сохраняет форму.");
            if (action != 1) return;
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
            Vector3 p = walker.transform.position;
            var surface = RangeGround.Surface(p);
            Vector3 offset = destination - p;
            offset.y = 0;
            Vector3 travel = Vector3.ClampMagnitude(offset, RangeGround.WalkingSpeed(surface) * Time.deltaTime);
            var next = p + travel;
            float floor = terrain.SampleHeight(next) + terrain.transform.position.y;
            float sole = p.y + (walker.center.y - walker.height * .5f) * walker.transform.lossyScale.y;
            travel.y = Mathf.Max(-9 * Time.deltaTime, floor - sole);
            walker.Move(travel);
            view.transform.position = walker.transform.position + new Vector3(0, 28, -13);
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
