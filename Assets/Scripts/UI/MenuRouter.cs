using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    public enum MenuScreen { Lobby, Loadout, Operator, Settings, Tasks, Result }
    public enum ContentState { Ready, Loading, Empty, Error }

    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuRouter : MonoBehaviour
    {
        static readonly string[] Titles = { "Лобби", "Снаряжение", "Оператор", "Настройки", "Задания", "Результат" };
        readonly Stack<MenuScreen> history = new();
        readonly Dictionary<MenuScreen, Action<VisualElement>> panels = new();
        VisualElement root, safe, content, overlay;
        ScrollView scroll, choices;
        Button close;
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
            if (HasModal || screen == Current || !AcceptInput()) return;
            history.Push(Current);
            Current = screen;
            Draw();
        }

        public void Back()
        {
            if (HasModal) { CloseModal(); return; }
            if (history.Count == 0 || !AcceptInput()) return;
            Current = history.Pop();
            Draw();
        }

        public bool ShowModal(string title, Action<VisualElement> populate)
        {
            if (HasModal || !AcceptInput()) return false;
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
            content.Clear();
            scroll.scrollOffset = Vector2.zero;
            root.Q<Label>("heading").text = Titles[(int)Current];
            root.Q<Label>("breadcrumb").text = Current == MenuScreen.Lobby ? "Меню" : "Меню  /  " + Titles[(int)Current];
            root.Q(className: "portrait").style.display = Current == MenuScreen.Operator ? DisplayStyle.Flex : DisplayStyle.None;
            if (panels.TryGetValue(Current, out var render)) render(content);
            else DrawDefaultPanel();
            if (Current != MenuScreen.Lobby) ActionButton(content, "Назад", Back);
            if (!HasModal) content.Q<Button>()?.Focus();
        }

        void DrawDefaultPanel()
        {
            if (Current == MenuScreen.Lobby)
            {
                Detail(content, (Mode ?? "Режим не выбран") + "   /   " + (Map ?? "Карта не выбрана"));
                ActionButton(content, "Параметры матча", () => ShowModal("Параметры матча", box =>
                {
                    Detail(box, "Командный бой   /   Greybox");
                    ActionButton(box, "Выбрать", () =>
                    {
                        CloseModal();
                        if (!HasModal) SetSelection("Командный бой", "Greybox");
                    }).AddToClassList("primary");
                })).AddToClassList("primary");
                var group = new VisualElement();
                group.AddToClassList("group");
                content.Add(group);
                foreach (MenuScreen screen in Enum.GetValues(typeof(MenuScreen)))
                    if (screen != MenuScreen.Lobby) ActionButton(group, Titles[(int)screen], () => Open(screen));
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
