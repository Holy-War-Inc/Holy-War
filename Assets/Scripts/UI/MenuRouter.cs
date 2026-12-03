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
    public enum MenuScreen { Lobby, Loadout, Operator, Settings, Tasks, Result, MatchSetup, LocalGame }
    public enum ContentState { Ready, Loading, Empty, Error }

    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuRouter : MonoBehaviour
    {
        const string SkinKey = "holywar.operator.armoredMulticam";
        static readonly string[] Titles = { "Главная", "Комплект", "Оператор", "Настройки", "Задания", "Результат", "Подготовка матча", "Локальная игра" };
        [SerializeField] GameObject multicam;
        [SerializeField] GameObject armoredMulticam;
        readonly Stack<MenuScreen> history = new();
        readonly Dictionary<MenuScreen, Action<VisualElement>> panels = new();
        VisualElement root, safe, content, overlay;
        ScrollView scroll, choices;
        Button close, openSettings, backSettings, localBack;
        MatchSetupView matchSetup;
        VisualElement setupElement;
        SettingsView settingsView;
        VisualElement settingsElement;
        bool launching;
        LobbyHeader lobbyHeader;
        GameObject lobbyStage;
        Renderer lobbyBackdrop;
        Material hangarBackdrop, depotBackdrop;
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
                matchSetup = new MatchSetupView(instance, ConfirmSelection, Back);
            }
            var settings = root.Q("settings-view");
            if (settings != null && settings != settingsElement)
            {
                settingsElement = settings;
                settingsView = new SettingsView(settings);
            }
            lobbyHeader = new LobbyHeader(root, this);
            openSettings = root.Q<Button>("open-settings");
            backSettings = root.Q<Button>("back-settings");
            openSettings.clicked += OpenSettings;
            backSettings.clicked += Back;
            localBack = root.Q<Button>("local-back");
            localBack.clicked += Back;
            if (Mode == null && Map == null)
            {
                var config = MatchConfig.LoadSelection();
                Mode = config.Mode;
                Map = config.Map;
            }
            lobbyStage = LobbyStage.Create(transform, out lobbyBackdrop);
            hangarBackdrop = lobbyBackdrop ? lobbyBackdrop.sharedMaterial : null;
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
            lobbyHeader.Dispose();
            safe.RemoveManipulator(skinRotation);
            Destroy(lobbyStage);
            escape.Dispose();
            openSettings.clicked -= OpenSettings;
            backSettings.clicked -= Back;
            localBack.clicked -= Back;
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
            if (Current == MenuScreen.Lobby) lobbyHeader.Update();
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
            root.EnableInClassList("lobby-narrow", area.width * size.x / Screen.width < 490);
            LobbyStage.FitBackdrop(lobbyBackdrop, Camera.main);
            if ((Current == MenuScreen.Lobby || Current == MenuScreen.LocalGame) && scroll.layout.height > 0)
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
            if (isActiveAndEnabled && (Current is MenuScreen.Lobby or MenuScreen.LocalGame)) Draw();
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
            bool localGame = Current == MenuScreen.LocalGame;
            bool showStage = lobby || localGame || Current == MenuScreen.Operator;
            root.EnableInClassList("lobby", lobby);
            root.EnableInClassList("local-game", localGame);
            root.EnableInClassList("operator", Current == MenuScreen.Operator);
            root.EnableInClassList("settings", settings);
            root.EnableInClassList("match-setup", Current == MenuScreen.MatchSetup);
            lobbyStage.SetActive(showStage);
            if (lobbyBackdrop)
            {
                if (localGame && !depotBackdrop)
                    depotBackdrop = Resources.Load<Material>("HolyWarLocalDepotMaterial");
                lobbyBackdrop.sharedMaterial = localGame && depotBackdrop ? depotBackdrop : hangarBackdrop;
            }
            lastSize = Vector2.zero;
            content.Clear();
            scroll.scrollOffset = Vector2.zero;
            root.Q<Label>("heading").text = Titles[(int)Current];
            root.Q<Label>("breadcrumb").text = lobby || settings || Current == MenuScreen.MatchSetup ? Titles[(int)Current] : "Меню  /  " + Titles[(int)Current];
            if (lobby) lobbyHeader.Refresh();
            if (panels.TryGetValue(Current, out var render)) render(content);
            else DrawDefaultPanel();
            if (!lobby && !settings && !localGame && Current != MenuScreen.MatchSetup && Current != MenuScreen.Operator)
                ActionButton(content, "Назад", Back);
            if (!HasModal && !settings)
            {
                var firstAction = lobby ? content.Q<Button>("local-game") ?? content.Q<Button>() : content.Q<Button>();
                firstAction?.Focus();
            }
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
            Current = history.Count > 0 ? history.Pop() : MenuScreen.Lobby;
            Draw();
        }

        void DrawLobby()
        {
            var features = new VisualElement { name = "lobby-features" };
            features.AddToClassList("lobby-column");
            features.AddToClassList("lobby-features");
            content.Add(features);
            AddLobbyCard(features, "nav-store", "Магазин", "Coming soon", "store",
                () => ShowModal("Магазин", box => Detail(box, "Магазин откроется позже.")));
            AddLobbyCard(features, "lobby-events", "События", "Coming soon", "events");
            AddLobbyCard(features, "lobby-tasks", "Задания", "Coming soon", "tasks");
            AddLobbyCard(features, "lobby-pass", "Боевой пропуск", "Coming soon", "pass");

            var right = new VisualElement();
            right.AddToClassList("lobby-column");
            right.AddToClassList("lobby-right");
            content.Add(right);

            var modes = new VisualElement { name = "lobby-modes" };
            modes.AddToClassList("lobby-modes");
            right.Add(modes);
            AddLobbyCard(modes, "online-game", "Сетевая игра", "Coming soon", "link").AddToClassList("card-online");
            AddLobbyCard(modes, "local-game", "Локальная игра", "С ботами", "local",
                () => Open(MenuScreen.LocalGame)).AddToClassList("card-local");
            AddLobbyCard(modes, "hardcore-game", "Хардкор", "Coming soon", "hardcore").AddToClassList("card-hardcore");

            AddLobbyCard(right, "nav-loadout", "Комплект", null, "kit",
                () => Open(MenuScreen.Loadout)).AddToClassList("card-loadout");
        }

        static Button AddLobbyCard(VisualElement group, string name, string title, string note, string icon, Action action = null)
        {
            var button = new Button(action) { name = name, tooltip = note == null ? title : title + " · " + note };
            button.AddToClassList("lobby-card");
            button.Add(CreateLobbyIcon(icon));
            var copy = new VisualElement { pickingMode = PickingMode.Ignore };
            copy.AddToClassList("lobby-card-copy");
            copy.Add(CreateCardLabel(title, "lobby-card-title"));
            if (note != null) copy.Add(CreateCardLabel(note, "lobby-card-note"));
            button.Add(copy);
            if (action != null) button.Add(CreateLobbyIcon("chevron"));
            button.SetEnabled(action != null);
            group.Add(button);
            return button;
        }

        void DrawLocalGame()
        {
            var dock = new VisualElement { name = "local-launch-dock" };
            dock.AddToClassList("launch-dock");
            content.Add(dock);
            dock.Add(CreatePerspectivePicker());

            var config = MatchConfig.Resolve(Mode, Map);
            var card = new Button(() => Open(MenuScreen.MatchSetup))
            {
                name = "edit-match",
                tooltip = "Выбрать режим и карту"
            };
            card.AddToClassList("launch-card");
            if (config?.IsPractice != true)
            {
                var art = new VisualElement { pickingMode = PickingMode.Ignore };
                art.AddToClassList("map-art");
                art.AddToClassList("launch-art");
                card.Add(art);
            }
            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("launch-info");
            var title = CreateCardLabel($"{Mode ?? "Режим не выбран"}\n{config?.DisplayMap ?? Map ?? "Карта не выбрана"}",
                "launch-title");
            title.name = "launch-title";
            info.Add(title);
            var detail = config == null ? "Выберите режим и карту." :
                config.IsPractice ? "Стрельбище  ·  Свободная практика" : $"{config.Format}  ·  {config.TimeLimitMinutes} мин";
            info.Add(CreateCardLabel(detail, "card-copy"));
            card.Add(info);
            card.Add(CreateCardLabel("›", "launch-arrow"));
            dock.Add(card);

            var launch = ActionButton(dock, "Играть", StartMatch);
            launch.name = "launch";
            launch.AddToClassList("primary");
            launch.SetEnabled(config != null);
        }

        static VisualElement CreateLobbyIcon(string icon)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("lobby-icon");
            element.AddToClassList(icon + "-icon");
            return element;
        }

        static Label CreateCardLabel(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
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

        void StartMatch()
        {
            var config = MatchConfig.Resolve(Mode, Map);
            if (config == null || Current != MenuScreen.LocalGame ||
                launching || HasModal || !AcceptInput()) return;
            config.SaveSelection();
            StartCoroutine(LoadMatch(config));
        }

        IEnumerator LoadMatch(MatchConfig config)
        {
            launching = true;
            skinRotation.Cancel();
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
            RenderState(content, ContentState.Error, "Не удалось открыть выбранную карту.", Draw);
        }

        void DrawDefaultPanel()
        {
            if (Current == MenuScreen.Lobby)
            {
                DrawLobby();
                return;
            }
            if (Current == MenuScreen.LocalGame)
            {
                DrawLocalGame();
                return;
            }
            if (Current == MenuScreen.Settings)
            {
                settingsView.Show(content);
                return;
            }
            if (Current == MenuScreen.MatchSetup)
            {
                matchSetup.Show(content, Mode, Map);
                return;
            }
            if (Current == MenuScreen.Operator)
            {
                DrawSkinPicker();
                return;
            }
            if (Current == MenuScreen.Loadout)
            {
                Detail(content, "Оружие и комплекты · Скоро");
                ActionButton(content, "Оператор", () => Open(MenuScreen.Operator)).name = "nav-operator";
                return;
            }
            string message = Current switch {
                MenuScreen.Tasks => "Доступных заданий пока нет. Новые задания · Скоро.",
                MenuScreen.Result => "Здесь появится результат завершённого матча.",
                _ => "Параметры пока недоступны."
            };
            RenderState(content, ContentState.Empty, message);
        }
    }
}
