using HolyWar.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchArrival : MonoBehaviour
    {
        FighterInput input;
        MatchConfig config;
        Deathmatch match;
        GreyboxArena arena;
        VisualElement root, field, result, container;
        Label clock, score, status;
        Button back, retry, resultBack;
        bool leaving, finished;
        Rect lastSafeArea;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DeveloperMatchMenu developerMenu;
#endif

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("match-document");
            container = root.Q("match");
            field = root.Q("arena");
            result = root.Q("result");
            clock = root.Q<Label>("clock");
            score = root.Q<Label>("score");
            status = root.Q<Label>("status");
            back = root.Q<Button>("return-lobby");
            resultBack = root.Q<Button>("result-lobby");
            retry = root.Q<Button>("retry");
            input = new FighterInput(field, Attack, ChangeStance);
            back.clicked += ReturnToLobby;
            resultBack.clicked += ReturnToLobby;
            retry.clicked += Replay;
            field.RegisterCallback<GeometryChangedEvent>(OnLayout);
            config = MatchConfig.Active?.IsPractice == false ? MatchConfig.Active : MatchConfig.TeamDeathmatch;
            root.Q<Label>("arrival-mode").text = $"{config.DisplayMap}   /   {config.Mode}   /   {config.Format}";
            match = new Deathmatch(config.TeamSize, config.ScoreLimit, config.TimeLimitMinutes * 60);
            arena = new GameObject("Greybox Arena").AddComponent<GreyboxArena>();
            arena.transform.SetParent(transform, false);
            arena.Populate(match, Camera.main, MatchConfig.ThirdPerson);
            finished = leaving = false;
            lastSafeArea = default;
            result.AddToClassList("match-hidden");
            field.RemoveFromClassList("finished");
            status.text = "Загрузка арены…";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            developerMenu = new DeveloperMatchMenu(root, container, back.parent, match, arena, Refresh, Replay);
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            developerMenu?.Dispose();
#endif
            input.Dispose();
            back.clicked -= ReturnToLobby;
            resultBack.clicked -= ReturnToLobby;
            retry.clicked -= Replay;
            field.UnregisterCallback<GeometryChangedEvent>(OnLayout);
            if (arena != null) Destroy(arena.gameObject);
        }

        void Update()
        {
            if (leaving) return;
            Rect safe = Screen.safeArea;
            if (safe != lastSafeArea && root.layout.width > 0 && root.layout.height > 0)
            {
                lastSafeArea = safe;
                float sx = root.layout.width / Screen.width, sy = root.layout.height / Screen.height;
                container.style.paddingLeft = safe.xMin * sx;
                container.style.paddingRight = (Screen.width - safe.xMax) * sx;
                container.style.paddingTop = (Screen.height - safe.yMax) * sy;
                container.style.paddingBottom = safe.yMin * sy;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                developerMenu.ApplyInsets(safe, sx, sy);
#endif
            }
            if (finished || match.Phase == MatchPhase.Loading) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            developerMenu.HandleKeyboard();
            if (developerMenu.IsOpen) return;
#endif
            input.Read(out var move, out var look, out bool sprint, out int lean);
            arena.Control(move, look, sprint, lean, Time.deltaTime);
            arena.Step(Time.deltaTime);
            Refresh();
        }

        void OnLayout(GeometryChangedEvent evt)
        {
            Rect bounds = field.worldBound;
            float w = root.layout.width, h = root.layout.height;
            if (!(w > 0 && h > 0 && bounds.width > 0 && bounds.height > 0)) return;
            arena.Resize(new Rect(bounds.x / w, 1 - bounds.yMax / h, bounds.width / w, bounds.height / h));
            match.Start();
            Refresh();
        }

        void Attack(Vector2 viewport)
        {
            if (leaving || finished || match.Phase != MatchPhase.InProgress) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (developerMenu.IsOpen) return;
#endif
            arena.Command(viewport);
            Refresh();
        }

        static string FormatTime(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

        void Refresh()
        {
            if (finished) return;
            int remaining = Mathf.CeilToInt(match.Duration - match.Elapsed);
            clock.text = FormatTime(remaining);
            score.text = $"{match.Allies}  :  {match.Enemies}   /   до {config.ScoreLimit}";
            if (match.Phase == MatchPhase.Completed)
            {
                finished = true;
                arena.PauseMovement(true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                developerMenu.HideForResult();
#endif
                field.AddToClassList("finished");
                field.Q("fighter-controls").style.display = DisplayStyle.None;
                back.AddToClassList("match-hidden");
                status.AddToClassList("match-hidden");
                root.Q<Label>("outcome").text = match.Outcome switch
                {
                    MatchOutcome.Draw => "Ничья",
                    MatchOutcome.Victory => "Победа",
                    _ => "Поражение"
                };
                root.Q<Label>("summary").text = $"Наши {match.Allies} · Соперник {match.Enemies}\nВремя матча {FormatTime(Mathf.FloorToInt(match.Elapsed))}\nУбийства {match.Kills} · Смерти {match.Deaths}";
                result.RemoveFromClassList("match-hidden");
                retry.Focus();
                return;
            }
            status.text = match.Phase == MatchPhase.PlayerDown
                ? $"Вы выбыли. Возрождение через {Mathf.CeilToInt(match[0].RespawnAt - match.Elapsed)} с"
                : $"Здоровье {match[0].Health}/{Deathmatch.MaxHealth}   ·   Движение слева / WASD · Обзор перетаскиванием · Касание цели для атаки.";
        }

        void ChangeStance()
        {
            if (finished || match.Phase != MatchPhase.InProgress) return;
            arena.ChangeStance();
            root.Q<Button>("stance").text = arena.StanceName;
        }

        void ReturnToLobby() => Load("MainMenu");
        void Replay() => Load(config.ScenePath);

        void Load(string scene)
        {
            if (leaving) return;
            leaving = true;
            SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
        }
    }
}
