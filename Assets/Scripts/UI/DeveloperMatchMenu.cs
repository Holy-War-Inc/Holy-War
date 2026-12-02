#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using HolyWar.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    sealed class DeveloperMatchMenu : IDisposable
    {
        const string Hidden = "match-hidden";
        readonly VisualElement hud, overlay;
        readonly Button open, close, heal, down, respawn, invulnerability;
        readonly Label status;
        readonly Deathmatch match;
        readonly GreyboxArena arena;
        readonly Action refreshHud;
        Focusable previousFocus;

        public bool IsOpen { get; private set; }

        public DeveloperMatchMenu(VisualElement root, VisualElement hud, VisualElement bar,
            Deathmatch match, GreyboxArena arena, Action refreshHud, Action replay)
        {
            this.hud = hud;
            this.match = match;
            this.arena = arena;
            this.refreshHud = refreshHud;

            open = AddButton(bar, "dev-menu", "Dev", Toggle);
            open.tooltip = "Меню разработчика (F10)";
            open.AddToClassList("match-dev-trigger");
            overlay = new VisualElement { name = "dev-overlay" };
            overlay.AddToClassList("overlay");
            overlay.AddToClassList(Hidden);
            overlay.RegisterCallback<NavigationCancelEvent>(OnCancel);
            root.Add(overlay);

            var dialog = new VisualElement();
            dialog.AddToClassList("dialog");
            dialog.AddToClassList("match-dev-dialog");
            overlay.Add(dialog);
            var header = new VisualElement();
            header.AddToClassList("dialog-head");
            dialog.Add(header);
            AddLabel(header, "Меню разработчика", "modal-title");
            close = AddButton(header, "dev-close", "×", Close);
            close.AddToClassList("match-dev-close");
            close.tooltip = "Закрыть меню";
            var scroll = new ScrollView();
            dialog.Add(scroll);
            status = AddLabel(scroll, "", "card-copy");
            status.name = "dev-status";

            var player = AddGroup(scroll, "Игрок");
            heal = AddButton(player, "dev-heal", "Восстановить здоровье", () => Run(match.DeveloperHealPlayer));
            down = AddButton(player, "dev-down", "Вывести из строя", () => Run(match.DeveloperDownPlayer));
            respawn = AddButton(player, "dev-respawn", "Возродить сразу", () => Run(match.DeveloperRespawnPlayer));
            invulnerability = AddButton(player, "dev-invulnerability", "", () =>
                Run(() => match.DeveloperInvulnerable = !match.DeveloperInvulnerable));

            var game = AddGroup(scroll, "Матч");
            AddButton(game, "dev-allies", "+1 союзникам", () => Run(() => match.DeveloperAddPoint(true)));
            AddButton(game, "dev-enemies", "+1 противникам", () => Run(() => match.DeveloperAddPoint(false)));
            AddButton(game, "dev-timeout", "Завершить по времени", () => Run(() => match.Advance(match.Duration)));
            AddButton(game, "dev-restart", "Начать заново", replay);
        }

        public void HandleKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f10Key.wasPressedThisFrame) Toggle();
            else if (IsOpen && keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        public void ApplyInsets(Rect safe, float xScale, float yScale)
        {
            overlay.style.paddingLeft = safe.xMin * xScale;
            overlay.style.paddingRight = (Screen.width - safe.xMax) * xScale;
            overlay.style.paddingTop = (Screen.height - safe.yMax) * yScale;
            overlay.style.paddingBottom = safe.yMin * yScale;
        }

        public void HideForResult()
        {
            Close();
            open.AddToClassList(Hidden);
        }

        public void Dispose()
        {
            Close();
            open.RemoveFromHierarchy();
            overlay.RemoveFromHierarchy();
        }

        void Toggle()
        {
            if (IsOpen) { Close(); return; }
            if (match.Phase == MatchPhase.Loading || match.Phase == MatchPhase.Completed) return;
            previousFocus = hud.focusController?.focusedElement;
            hud.SetEnabled(false);
            IsOpen = true;
            arena.PauseMovement(true);
            UpdateControls();
            overlay.RemoveFromClassList(Hidden);
            close.Focus();
        }

        void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            arena.PauseMovement(false);
            overlay.AddToClassList(Hidden);
            hud.SetEnabled(true);
            (previousFocus ?? open).Focus();
            previousFocus = null;
        }

        void OnCancel(NavigationCancelEvent evt)
        {
            Close();
            evt.StopPropagation();
        }

        void Run(Action command)
        {
            if (!IsOpen || match.Phase == MatchPhase.Completed) return;
            command();
            arena.DeveloperRefreshPlayer();
            UpdateControls();
            refreshHud();
        }

        void UpdateControls()
        {
            bool alive = match.Phase == MatchPhase.InProgress;
            heal.SetEnabled(alive && match[0].Health < Deathmatch.MaxHealth);
            down.SetEnabled(alive);
            respawn.SetEnabled(!alive);
            invulnerability.text = match.DeveloperInvulnerable ? "Неуязвимость вкл." : "Неуязвимость выкл.";
            status.text = $"Пауза · Здоровье {match[0].Health}/{Deathmatch.MaxHealth} · Счёт {match.Allies}:{match.Enemies}";
        }

        static VisualElement AddGroup(VisualElement parent, string title)
        {
            AddLabel(parent, title, "section-label").AddToClassList("match-dev-section");
            var group = new VisualElement();
            group.AddToClassList("group");
            parent.Add(group);
            return group;
        }

        static Label AddLabel(VisualElement parent, string text, string styleClass)
        {
            var label = new Label(text);
            label.AddToClassList(styleClass);
            parent.Add(label);
            return label;
        }

        static Button AddButton(VisualElement parent, string name, string text, Action click)
        {
            var button = new Button(click) { name = name, text = text };
            parent.Add(button);
            return button;
        }
    }
}
#endif
