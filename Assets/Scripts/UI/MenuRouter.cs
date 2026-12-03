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
        const string SkinKey = "holywar.operator.armoredMulticam";
        static readonly string[] Titles = { "Лобби", "Снаряжение", "Оператор", "Настройки", "Задания", "Результат", "Параметры матча" };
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
                matchSetup = new MatchSetupView(instance, ConfirmSelection, Back);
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

        void OpenSettings() => Open(MenuScreen.Settings);

        void Update() => ApplyInsets();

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
            if (Current == MenuScreen.Lobby || Current == MenuScreen.Operator)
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
            lobbyStage.SetActive(showStage);
            lastSize = Vector2.zero;
            content.Clear();
            scroll.scrollOffset = Vector2.zero;
            root.Q<Label>("heading").text = Titles[(int)Current];
            root.Q<Label>("breadcrumb").text = lobby || settings ? Titles[(int)Current] : "Меню  /  " + Titles[(int)Current];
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
            var uniform = new Button { name = "skin-multicam", text = "Multicam · форма" };
            var armor = new Button { name = "skin-multicam-armored", text = "Multicam · броня" };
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

        void DrawLaunchCard()
        {
            var config = MatchConfig.Resolve(Mode, Map);
            var card = new Button(() => Open(MenuScreen.MatchSetup))
            {
                name = "edit-match",
                tooltip = "Выбрать режим и карту"
            };
            card.AddToClassList("launch-card");
            var dock = new VisualElement();
            dock.AddToClassList("launch-dock");
            content.Add(dock);
            dock.Add(card);
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("map-art");
            art.AddToClassList("launch-art");
            if (config?.IsPractice != true) card.Add(art);
            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("launch-info");
            card.Add(info);
            var title = new Label($"{Mode ?? "Режим не выбран"}\n{Map ?? "Карта не выбрана"}");
            title.name = "launch-title";
            title.pickingMode = PickingMode.Ignore;
            title.AddToClassList("launch-title");
            info.Add(title);
            var detail = new Label(config == null ? "Для запуска выберите режим и карту." :
                config.IsPractice ? "Стрельбище  ·  Свободная практика" : $"{config.Format}  ·  {config.TimeLimitMinutes} мин");
            detail.pickingMode = PickingMode.Ignore;
            detail.AddToClassList("card-copy");
            info.Add(detail);
            var arrow = new Label("›") { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("launch-arrow");
            card.Add(arrow);
            var launch = ActionButton(dock, "Играть", StartMatch);
            launch.name = "launch";
            launch.AddToClassList("primary");
            launch.SetEnabled(config != null);
            var perspective = new RadioButtonGroup("Вид камеры", new List<string> { "1-е лицо", "3-е лицо" })
            {
                name = "perspective",
                value = MatchConfig.ThirdPerson ? 1 : 0
            };
            perspective.RegisterValueChangedCallback(evt => MatchConfig.SelectThirdPerson(evt.newValue == 1));
            dock.Insert(0, perspective);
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
            openSettings.SetEnabled(false);
            skinRotation.Cancel();
            MatchConfig.Active = config;
            RenderState(content, ContentState.Loading, config.Mode + "   /   " + config.Map);
            SceneManager.LoadSceneAsync(config.ScenePath);
        }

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
            string message = Current switch {
                MenuScreen.Loadout => "Комплект снаряжения ещё не назначен.",
                MenuScreen.Tasks => "Доступных заданий пока нет.",
                MenuScreen.Result => "Здесь появится результат завершённого матча.",
                _ => "Параметры пока недоступны."
            };
            RenderState(content, ContentState.Empty, message);
        }
    }
}
