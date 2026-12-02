using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    public enum MenuScreen { Lobby, Loadout, Operator, Settings, Tasks, Result, MatchSetup }
    public enum ContentState { Ready, Loading, Empty, Error }

    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuRouter : MonoBehaviour
    {
        static readonly string[] Titles = { "Лобби", "Снаряжение", "Оператор", "Настройки", "Задания", "Результат", "Параметры матча" };
        readonly Stack<MenuScreen> history = new();
        readonly Dictionary<MenuScreen, Action<VisualElement>> panels = new();
        VisualElement root, safe, content, overlay;
        ScrollView scroll, choices;
        Button close;
        MatchSetupView matchSetup;
        VisualElement setupElement;
        bool launching;
        GameObject lobbyStage;
        Focusable returnFocus;
        InputAction escape;
        double nextInput;
        public MenuScreen Current { get; private set; }
        public string Mode { get; private set; }
        public string Map { get; private set; }
        public bool HasModal { get; private set; }

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            safe = root.Q("safe");
            overlay = root.Q("overlay");
            scroll = root.Q<ScrollView>("scroll");
            choices = root.Q<ScrollView>("choices");
            content = root.Q("content");
            var instance = root.Q("match-setup");
            if (instance != null && instance != setupElement)
            {
                setupElement = instance;
                matchSetup = new MatchSetupView(instance, ConfirmSelection, Back);
            }
            if (Mode == null && Map == null)
            {
                var config = MatchConfig.LoadSelection();
                Mode = config.Mode;
                Map = config.Map;
            }
            lobbyStage = LobbyStage.Create(transform);
            close = root.Q<Button>("close");
            close.clicked += CloseModal;
            overlay.style.display = DisplayStyle.None;
            root.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            root.RegisterCallback<NavigationCancelEvent>(OnCancel);
            escape = new InputAction("Menu Back", InputActionType.Button, "<Keyboard>/escape");
            escape.performed += HandleEscape;
            escape.Enable();
            Draw();
        }

        void OnDisable()
        {
            Destroy(lobbyStage);
            escape.Dispose();
            close.clicked -= CloseModal;
            root.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            root.UnregisterCallback<NavigationCancelEvent>(OnCancel);
            HasModal = false;
            returnFocus = null;
            nextInput = 0;
        }

        void OnCancel(NavigationCancelEvent evt)
        {
            Back();
            evt.StopPropagation();
        }

        void HandleEscape(InputAction.CallbackContext context) => Back();

        void Update()
        {
            ApplyInsets();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Keyboard.current?.f10Key.wasPressedThisFrame == true) ToggleDeveloperMenu();
#endif
        }

        Rect lastArea;
        Vector2 lastSize;
        void OnGeometry(GeometryChangedEvent evt)
        {
            root.EnableInClassList("compact", evt.newRect.width < 610);
            lastSize = Vector2.zero;
            ApplyInsets();
        }

        void ApplyInsets()
        {
            var area = Screen.safeArea;
            var size = root.layout.size;
            if (size == lastSize && area == lastArea || Screen.width <= 0 || Screen.height <= 0) return;
            if (Current == MenuScreen.Lobby)
                root.Q(className: "stage").style.minHeight = Mathf.Max(300, area.height * size.y / Screen.height - 54);
            else root.Q(className: "stage").style.minHeight = StyleKeyword.Null;
            lastSize = size;
            lastArea = area;
            safe.style.marginLeft = overlay.style.paddingLeft = area.xMin * size.x / Screen.width;
            safe.style.marginRight = overlay.style.paddingRight = (Screen.width - area.xMax) * size.x / Screen.width;
            safe.style.marginTop = overlay.style.paddingTop = (Screen.height - area.yMax) * size.y / Screen.height;
            safe.style.marginBottom = overlay.style.paddingBottom = area.yMin * size.y / Screen.height;
        }

        // Realtime also advances when gameplay pauses timeScale.
        bool AcceptInput()
        {
            var now = Time.realtimeSinceStartupAsDouble;
            if (now < nextInput) return false;
            nextInput = now + 0.16;
            return true;
        }

        public void Open(MenuScreen screen)
        {
            if (launching || HasModal || screen == Current || !AcceptInput()) return;
            history.Push(Current);
            Current = screen;
            Draw();
        }

        public void Back()
        {
            if (launching) return;
            if (HasModal) { CloseModal(); return; }
            if (history.Count == 0 || !AcceptInput()) return;
            Current = history.Pop();
            Draw();
        }

        public bool ShowModal(string title, Action<VisualElement> populate)
        {
            if (launching || HasModal || !AcceptInput()) return false;
            choices.Clear();
            populate(choices.contentContainer);
            root.Q<Label>("modal-title").text = title;
            returnFocus = root.focusController?.focusedElement;
            HasModal = true;
            safe.SetEnabled(false);
            overlay.style.display = DisplayStyle.Flex;
            close.Focus();
            return true;
        }

        public void CloseModal()
        {
            if (!HasModal || !AcceptInput()) return;
            HideModal();
        }

        void HideModal()
        {
            HasModal = false;
            overlay.style.display = DisplayStyle.None;
            safe.SetEnabled(true);
            choices.Clear();
            returnFocus?.Focus();
            returnFocus = null;
        }

        public void SetSelection(string mode, string map)
        {
            Mode = mode;
            Map = map;
            if (isActiveAndEnabled && Current == MenuScreen.Lobby) Draw();
        }

        // Feature owners can replace one panel while keeping the shell and navigation.
        public void SetPanel(MenuScreen screen, Action<VisualElement> render)
        {
            if (render == null) panels.Remove(screen);
            else panels[screen] = render;
            if (isActiveAndEnabled && screen == Current) Draw();
        }

        public static void RenderState(VisualElement target, ContentState state, string message, Action retry = null)
        {
            target.Clear();
            string caption = state switch {
                ContentState.Loading => "Загрузка…", ContentState.Empty => "Пока пусто",
                ContentState.Error => "Ошибка загрузки", _ => ""
            };
            if (caption.Length > 0) target.Add(new Label(caption) { name = "status" });
            if (!string.IsNullOrEmpty(message)) Detail(target, message);
            if (state == ContentState.Error && retry != null) ActionButton(target, "Повторить", retry);
        }

        static Button ActionButton(VisualElement target, string title, Action action)
        {
            var button = new Button(action) { text = title };
            target.Add(button);
            return button;
        }

        static void Detail(VisualElement target, string text)
        {
            var label = new Label(text);
            label.AddToClassList("detail");
            target.Add(label);
        }

        void Draw()
        {
            bool lobby = Current == MenuScreen.Lobby;
            root.EnableInClassList("lobby", lobby);
            lobbyStage.SetActive(lobby);
            lastSize = Vector2.zero;
            content.Clear();
            scroll.scrollOffset = Vector2.zero;
            root.Q<Label>("heading").text = Titles[(int)Current];
            root.Q<Label>("breadcrumb").text = Current == MenuScreen.Lobby ? "Меню" : "Меню  /  " + Titles[(int)Current];
            root.Q(className: "portrait").style.display = Current == MenuScreen.Operator ? DisplayStyle.Flex : DisplayStyle.None;
            if (panels.TryGetValue(Current, out var render)) render(content);
            else DrawDefaultPanel();
            if (Current != MenuScreen.Lobby && Current != MenuScreen.MatchSetup) ActionButton(content, "Назад", Back);
            if (!HasModal) content.Q<Button>()?.Focus();
        }

        void ConfirmSelection(string mode, string map)
        {
            if (Current != MenuScreen.MatchSetup || HasModal || !AcceptInput()) return;
            var config = MatchConfig.Resolve(mode, map);
            if (config == null) return;

            config.SaveSelection();
            SetSelection(mode, map);
            history.Clear();
            Current = MenuScreen.Lobby;
            Draw();
        }

        void DrawLaunchCard()
        {
            var config = MatchConfig.Resolve(Mode, Map);
            var card = new VisualElement();
            card.AddToClassList("launch-card");
            var dock = new VisualElement();
            dock.AddToClassList("launch-dock");
            content.Add(dock);
            dock.Add(card);
            var art = new VisualElement();
            art.AddToClassList("map-art");
            art.AddToClassList("launch-art");
            if (config?.IsPractice != true) card.Add(art);
            var info = new VisualElement();
            info.AddToClassList("launch-info");
            card.Add(info);
            var title = new Label((Mode ?? "Режим не выбран") + "   /   " + (Map ?? "Карта не выбрана"));
            title.name = "launch-title";
            title.AddToClassList("launch-title");
            info.Add(title);
            var detail = new Label(config == null ? "Для запуска выберите режим и карту." :
                config.IsPractice ? "Стрельбище  ·  Свободная практика" : $"{config.Format}  ·  {config.TimeLimitMinutes} мин");
            detail.AddToClassList("card-copy");
            info.Add(detail);
            var actions = new VisualElement();
            actions.AddToClassList("launch-actions");
            dock.Add(actions);
            ActionButton(actions, "Выбор карты", () => Open(MenuScreen.MatchSetup)).name = "edit-match";
            var launch = ActionButton(actions, "Играть", StartMatch);
            launch.name = "launch";
            launch.AddToClassList("primary");
            launch.SetEnabled(config != null);
            var perspective = new RadioButtonGroup("Вид камеры", new List<string> { "1-е лицо", "3-е лицо" })
            {
                name = "perspective",
                value = MatchConfig.ThirdPerson ? 1 : 0
            };
            perspective.RegisterValueChangedCallback(evt => MatchConfig.SelectThirdPerson(evt.newValue == 1));
            dock.Add(perspective);
        }

        void StartMatch()
        {
            var config = MatchConfig.Resolve(Mode, Map);
            if (config == null || Current != MenuScreen.Lobby || launching || HasModal || !AcceptInput()) return;
            LoadMatch(config);
        }

        void LoadMatch(MatchConfig config)
        {
            if (!Application.CanStreamedLevelBeLoaded(config.ScenePath))
            {
                RenderState(content, ContentState.Error, "Сцена выбранной карты отсутствует в сборке.", Draw);
                return;
            }
            launching = true;
            MatchConfig.Active = config;
            RenderState(content, ContentState.Loading, config.Mode + "   /   " + config.Map);
            SceneManager.LoadSceneAsync(config.ScenePath);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void ToggleDeveloperMenu()
        {
            if (Current != MenuScreen.Lobby || launching) return;
            if (HasModal && choices.Q<Button>("dev-launch") != null) CloseModal();
            else ShowModal("Меню разработчика", box =>
            {
                Detail(box, "Открывает командный бой на Greybox сразу, с настройками по умолчанию.");
                ActionButton(box, "Запустить Greybox", StartDeveloperMatch).name = "dev-launch";
            });
        }

        void StartDeveloperMatch()
        {
            if (launching || !HasModal || !AcceptInput()) return;
            HideModal();
            LoadMatch(MatchConfig.TeamDeathmatch);
        }
#endif

        void DrawDefaultPanel()
        {
            if (Current == MenuScreen.Lobby)
            {
                DrawLaunchCard();
                var group = new VisualElement();
                group.AddToClassList("lobby-nav");
                content.Add(group);
                foreach (var screen in new[] { MenuScreen.Loadout, MenuScreen.Operator, MenuScreen.Tasks, MenuScreen.Result })
                    ActionButton(group, Titles[(int)screen], () => Open(screen));
                ActionButton(group, "Настройки", () => ShowModal("Настройки", box =>
                    Detail(box, "Здесь будут общие настройки игры.")));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                ActionButton(group, "Меню разработчика", ToggleDeveloperMenu).name = "dev-menu";
#endif
                return;
            }
            if (Current == MenuScreen.MatchSetup)
            {
                matchSetup.Show(content, Mode, Map);
                return;
            }
            string message = Current switch {
                MenuScreen.Operator => "Боец · базовая экипировка",
                MenuScreen.Loadout => "Комплект снаряжения ещё не назначен.",
                MenuScreen.Tasks => "Доступных заданий пока нет.",
                MenuScreen.Result => "Здесь появится результат завершённого матча.",
                _ => "Параметры пока недоступны."
            };
            RenderState(content, Current == MenuScreen.Operator ? ContentState.Ready : ContentState.Empty, message);
        }
    }
}
