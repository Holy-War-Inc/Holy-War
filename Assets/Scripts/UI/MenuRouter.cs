using System.Collections;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Screen = UnityEngine.Device.Screen;

namespace HolyWar.UI
{
    public enum MenuScreen { Lobby, Loadout, Operator, Settings, Tasks, Result, MatchSetup }
    public enum ContentState { Ready, Loading, Empty, Error }

    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuRouter : MonoBehaviour
    {
        const string SkinKey = "holywar.operator.armoredMulticam";
        static readonly string[] Titles = { "Главная", "Снаряжение", "Оператор", "Настройки", "Задания", "Результат", "Подготовка матча" };
        [SerializeField] GameObject multicam;
        [SerializeField] GameObject armoredMulticam;
        readonly Stack<MenuScreen> history = new();
        readonly Dictionary<MenuScreen, Action<VisualElement>> panels = new();
        VisualElement root, safe, content, overlay;
        ScrollView scroll, choices;
        Button close, openSettings, backSettings;
        MatchSetupView matchSetup;
        VisualElement setupElement;
        SettingsView settingsView;
        VisualElement settingsElement;
        bool launching;
        bool hasNotice = true;
        GameObject lobbyStage;
        GameObject lobbySkin;
        LobbyStage.DragRotation skinRotation;
        bool armored;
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
                matchSetup = new MatchSetupView(instance, ConfirmSelection, StartMatch, Back);
            }
            var settings = root.Q("settings-view");
            if (settings != null && settings != settingsElement)
            {
                settingsElement = settings;
                settingsView = new SettingsView(settings);
            }
            openSettings = root.Q<Button>("open-settings");
            backSettings = root.Q<Button>("back-settings");
            openSettings.clicked += OpenSettings;
            backSettings.clicked += Back;
            if (Mode == null && Map == null)
            {
                var config = MatchConfig.LoadSelection();
                Mode = config.Mode;
                Map = config.Map;
            }
            lobbyStage = LobbyStage.Create(transform);
            skinRotation = new LobbyStage.DragRotation(Camera.main, root);
            safe.AddManipulator(skinRotation);
            armored = PlayerPrefs.GetInt(SkinKey) == 1;
            UpdateLobbySkin();
            close = root.Q<Button>("close");
            close.clicked += CloseModal;
            overlay.style.display = DisplayStyle.None;
            root.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            scroll.RegisterCallback<GeometryChangedEvent>(OnScrollGeometry);
            root.RegisterCallback<NavigationCancelEvent>(OnCancel);
            escape = new InputAction("Menu Back", InputActionType.Button, "<Keyboard>/escape");
            escape.performed += HandleEscape;
            escape.Enable();
            Draw();
        }

        void OnDisable()
        {
            safe.RemoveManipulator(skinRotation);
            Destroy(lobbyStage);
            escape.Dispose();
            openSettings.clicked -= OpenSettings;
            backSettings.clicked -= Back;
            close.clicked -= CloseModal;
            root.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            scroll.UnregisterCallback<GeometryChangedEvent>(OnScrollGeometry);
            root.UnregisterCallback<NavigationCancelEvent>(OnCancel);
            HasModal = false;
            returnFocus = null;
            nextInput = 0;
            launching = false;
        }

        void OnCancel(NavigationCancelEvent evt)
        {
            Back();
            evt.StopPropagation();
        }

        void HandleEscape(InputAction.CallbackContext context) => Back();

        void OpenSettings() => Open(MenuScreen.Settings);

        void Update()
        {
            ApplyInsets();
            if (lobbySkin && lobbySkin.activeInHierarchy)
                LobbyStage.AnimateIdle(lobbySkin.transform, Time.unscaledTime);
        }

        Rect lastArea;
        Vector2 lastSize;
        void OnGeometry(GeometryChangedEvent evt)
        {
            root.EnableInClassList("compact", evt.newRect.width < 610);
            lastSize = Vector2.zero;
            ApplyInsets();
        }

        void OnScrollGeometry(GeometryChangedEvent evt)
        {
            lastSize = Vector2.zero;
            ApplyInsets();
        }

        void ApplyInsets()
        {
            var area = Screen.safeArea;
            var size = root.layout.size;
            if (!(size.x > 0 && size.y > 0) || Screen.width <= 0 || Screen.height <= 0 ||
                size == lastSize && area == lastArea) return;
            if (Current == MenuScreen.Lobby && scroll.layout.height > 0)
                root.Q(className: "stage").style.minHeight = Mathf.Max(268, scroll.layout.height - 2f);
            else if (Current == MenuScreen.Operator)
                root.Q(className: "stage").style.minHeight = Mathf.Max(268, area.height * size.y / Screen.height - 54f);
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
            skinRotation.Cancel();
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
            skinRotation.Cancel();
            bool lobby = Current == MenuScreen.Lobby;
            bool settings = Current == MenuScreen.Settings;
            bool showStage = lobby || Current == MenuScreen.Operator;
            root.EnableInClassList("lobby", lobby);
            root.EnableInClassList("operator", Current == MenuScreen.Operator);
            root.EnableInClassList("settings", settings);
            root.EnableInClassList("match-setup", Current == MenuScreen.MatchSetup);
            lobbyStage.SetActive(showStage);
            lastSize = Vector2.zero;
            content.Clear();
            root.Q("lobby-footer").Clear();
            scroll.scrollOffset = Vector2.zero;
            root.Q<Label>("heading").text = Titles[(int)Current];
            root.Q<Label>("breadcrumb").text = lobby || settings || Current == MenuScreen.MatchSetup ? Titles[(int)Current] : "Меню  /  " + Titles[(int)Current];
            if (lobby) DrawLobbyChrome();
            if (panels.TryGetValue(Current, out var render)) render(content);
            else DrawDefaultPanel();
            if (!lobby && !settings && Current != MenuScreen.MatchSetup && Current != MenuScreen.Operator)
                ActionButton(content, "Назад", Back);
            if (!HasModal && !settings) content.Q<Button>()?.Focus();
        }

        void UpdateLobbySkin()
        {
            Quaternion? rotation = null;
            if (lobbySkin)
            {
                rotation = lobbySkin.transform.localRotation;
                lobbySkin.SetActive(false);
                lobbySkin.transform.SetParent(null, false);
                Destroy(lobbySkin);
            }
            var model = armored ? armoredMulticam : multicam;
            lobbySkin = model ? LobbyStage.ShowSkin(lobbyStage.transform, model) : null;
            if (lobbySkin && rotation.HasValue) lobbySkin.transform.localRotation = rotation.Value;
            skinRotation.SetFighter(lobbySkin);
        }

        void DrawSkinPicker()
        {
            var picker = new VisualElement();
            picker.AddToClassList("skin-picker");
            content.Add(picker);
            Detail(picker, "Выбор скина");
            var uniform = new Button { name = "skin-multicam", text = "Мультикам · форма" };
            var armor = new Button { name = "skin-multicam-armored", text = "Мультикам · броня" };
            uniform.clicked += () => Select(false);
            armor.clicked += () => Select(true);
            picker.Add(uniform);
            picker.Add(armor);
            ActionButton(picker, "Назад", Back);
            ShowSelection();

            void ShowSelection()
            {
                uniform.EnableInClassList("chosen", !armored);
                armor.EnableInClassList("chosen", armored);
            }

            void Select(bool withArmor)
            {
                if (withArmor == armored) return;
                armored = withArmor;
                PlayerPrefs.SetInt(SkinKey, armored ? 1 : 0);
                PlayerPrefs.Save();
                UpdateLobbySkin();
                ShowSelection();
            }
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

        void DrawMatchEntry()
        {
            var launch = ActionButton(content, "В БОЙ", () => Open(MenuScreen.MatchSetup));
            launch.name = "edit-match";
            launch.AddToClassList("primary");
            launch.AddToClassList("lobby-match-entry");
        }

        static RadioButtonGroup CreatePerspectivePicker()
        {
            var perspective = new RadioButtonGroup("Вид камеры", new List<string> { "1-е лицо", "3-е лицо" })
            {
                name = "perspective",
                value = MatchConfig.ThirdPerson ? 1 : 0
            };
            perspective.RegisterValueChangedCallback(evt => MatchConfig.SelectThirdPerson(evt.newValue == 1));
            return perspective;
        }

        void StartMatch(string mode, string map)
        {
            var config = MatchConfig.Resolve(mode, map);
            if (config == null || Current != MenuScreen.MatchSetup || launching || HasModal || !AcceptInput()) return;
            config.SaveSelection();
            SetSelection(mode, map);
            StartCoroutine(LoadMatch(config));
        }

        IEnumerator LoadMatch(MatchConfig config)
        {
            launching = true;
            skinRotation.Cancel();
            root.Q("lobby-profile").SetEnabled(false);
            root.Q("lobby-footer").SetEnabled(false);
            RenderState(content, ContentState.Ready, config.IsPractice ? "Подготовка тренировки…" : "Поиск локального матча…");
            yield return null;

            if (Application.CanStreamedLevelBeLoaded(config.ScenePath))
            {
                MatchConfig.Active = config;
                RenderState(content, ContentState.Loading, config.Mode + " / " + config.DisplayMap);
                var operation = SceneManager.LoadSceneAsync(config.ScenePath);
                if (operation != null) yield break;
                MatchConfig.Active = null;
            }

            launching = false;
            root.Q("lobby-profile").SetEnabled(true);
            root.Q("lobby-footer").SetEnabled(true);
            RenderState(content, ContentState.Error, "Не удалось открыть выбранную карту.", Draw);
        }

        void DrawLobbyChrome()
        {
            var profile = root.Q("lobby-profile");
            while (profile.childCount > 1) profile.RemoveAt(0);
            profile.Add(new VisualElement { name = "avatar", tooltip = "Аватар оператора" });
            var identity = new VisualElement { name = "identity" };
            profile.Add(identity);
            identity.Add(new Label("Рекрут · ур. 1") { name = "player-name" });
            identity.Add(new ProgressBar { name = "xp", highValue = 100, title = "Опыт 0 / 100" });
            profile.Add(new Label("Офлайн") { name = "connection", tooltip = "Локальный профиль" });
            profile.Add(new Label("Кредиты  0    Жетоны  0") { name = "currencies" });
            Locked(profile, "+", "Пополнение · Скоро");
            var notices = ActionButton(profile, hasNotice ? "Увед. •" : "Увед.", () =>
            {
                if (ShowModal("Уведомления", box => Detail(box, hasNotice
                    ? "Командный пункт открыт. Командный бой и тренировка доступны локально."
                    : "Новых уведомлений нет.")))
                {
                    hasNotice = false;
                    profile.Q<Button>("notices").text = "Увед.";
                    profile.Q<Button>("notices").RemoveFromClassList("unread");
                }
            });
            notices.name = "notices";
            notices.EnableInClassList("unread", hasNotice);
            openSettings.BringToFront();

            var footer = root.Q("lobby-footer");
            AddTab("home", "Главная", MenuScreen.Lobby);
            AddTab("loadout", "Снаряжение", MenuScreen.Loadout, !panels.ContainsKey(MenuScreen.Loadout));
            AddTab("operator", "Оператор", MenuScreen.Operator);
            AddTab("tasks", "Задания", MenuScreen.Tasks);
            AddTab("store", "Магазин", null, true);

            void AddTab(string key, string title, MenuScreen? screen, bool soon = false)
            {
                var tab = new Button(() =>
                {
                    if (screen.HasValue) Open(screen.Value);
                }) { name = "nav-" + key, tooltip = soon ? title + " · Скоро" : title };
                AddNavContent(tab, key, title, soon);

                bool current = screen == Current;
                tab.EnableInClassList("nav-current", current);
                tab.SetEnabled(screen.HasValue && !current);
                footer.Add(tab);
            }
        }

        static void AddNavContent(Button button, string key, string title, bool soon)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("nav-icon");
            icon.generateVisualContent += context => DrawNavIcon(context, key, icon.resolvedStyle.color);
            button.Add(icon);
            var caption = new Label(title) { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("nav-caption");
            button.Add(caption);
            if (soon)
            {
                var status = new Label("Скоро") { pickingMode = PickingMode.Ignore };
                status.AddToClassList("nav-soon");
                button.Add(status);
            }
        }

        static void DrawNavIcon(MeshGenerationContext context, string key, Color color)
        {
            var pen = context.painter2D;
            pen.strokeColor = color;
            pen.lineWidth = 1.5f;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;

            void Stroke(params (float x, float y)[] points)
            {
                pen.BeginPath();
                pen.MoveTo(new Vector2(points[0].x, points[0].y));
                for (int i = 1; i < points.Length; i++)
                    pen.LineTo(new Vector2(points[i].x, points[i].y));
                pen.Stroke();
            }

            switch (key)
            {
                case "home":
                    Stroke((2, 9), (10, 2), (18, 9));
                    Stroke((4, 8), (4, 18), (8, 18), (8, 13), (12, 13), (12, 18), (16, 18), (16, 8));
                    break;
                case "loadout":
                    Stroke((2, 7), (18, 7), (18, 17), (2, 17), (2, 7));
                    Stroke((7, 7), (7, 4), (13, 4), (13, 7));
                    Stroke((2, 11), (8, 11), (8, 13), (12, 13), (12, 11), (18, 11));
                    break;
                case "operator":
                    Stroke((3, 10), (4, 6), (7, 3), (13, 3), (16, 6), (17, 10), (3, 10));
                    Stroke((5, 10), (6, 15), (10, 18), (14, 15), (15, 10));
                    break;
                case "tasks":
                    Stroke((6, 4), (3, 4), (3, 18), (17, 18), (17, 4), (14, 4));
                    Stroke((6, 3), (14, 3), (14, 6), (6, 6), (6, 3));
                    Stroke((6, 12), (9, 15), (14, 10));
                    break;
                case "events":
                    Stroke((3, 5), (17, 5), (17, 18), (3, 18), (3, 5));
                    Stroke((6, 2), (6, 7));
                    Stroke((14, 2), (14, 7));
                    Stroke((3, 9), (17, 9));
                    Stroke((7, 13), (13, 13));
                    break;
                case "pass":
                    Stroke((3, 5), (17, 5), (17, 8), (14, 10), (17, 12), (17, 15),
                        (3, 15), (3, 12), (6, 10), (3, 8), (3, 5));
                    Stroke((10, 8), (10, 12));
                    break;
                case "season":
                    Stroke((5, 18), (5, 3), (16, 3), (13, 7), (16, 11), (5, 11));
                    break;
                case "store":
                    Stroke((2, 7), (18, 7), (17, 18), (3, 18), (2, 7));
                    Stroke((6, 7), (6, 5), (8, 3), (12, 3), (14, 5), (14, 7));
                    break;
            }
        }

        static void AddShortcut(VisualElement parent, string key, string title, Action action)
        {
            bool soon = action == null;
            var button = new Button(action) { name = "shortcut-" + key, tooltip = soon ? title + " · Скоро" : title };
            AddNavContent(button, key, title, soon);
            button.SetEnabled(!soon);
            parent.Add(button);
        }

        static void Locked(VisualElement parent, string title, string tooltip = null)
        {
            var button = ActionButton(parent, title, null);
            button.tooltip = tooltip;
            button.SetEnabled(false);
        }

        void DrawDefaultPanel()
        {
            if (Current == MenuScreen.Lobby)
            {
                DrawMatchEntry();
                var group = new VisualElement();
                group.AddToClassList("lobby-nav");
                content.Add(group);
                AddShortcut(group, "events", "События", () => ShowModal("События", box =>
                    Detail(box, "Открытие командного пункта — локальная сводка.")));
                AddShortcut(group, "tasks", "Задания", () => Open(MenuScreen.Tasks));
                AddShortcut(group, "pass", "Боевой пропуск", null);
                AddShortcut(group, "season", "Сезон", null);
                return;
            }
            if (Current == MenuScreen.Settings)
            {
                settingsView.Show(content);
                return;
            }
            if (Current == MenuScreen.MatchSetup)
            {
                matchSetup.Show(content, Mode, Map, CreatePerspectivePicker());
                return;
            }
            if (Current == MenuScreen.Operator)
            {
                DrawSkinPicker();
                return;
            }
            string message = Current switch {
                MenuScreen.Loadout => "Оружие и комплекты · Скоро",
                MenuScreen.Tasks => "Доступных заданий пока нет. Новые задания · Скоро.",
                MenuScreen.Result => "Здесь появится результат завершённого матча.",
                _ => "Параметры пока недоступны."
            };
            RenderState(content, ContentState.Empty, message);
        }
    }
}
