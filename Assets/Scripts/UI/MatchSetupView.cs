using System;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    internal sealed class MatchSetupView
    {
        readonly VisualElement view;
        readonly Button mode, map, confirm;
        readonly Label modeState, mapState;
        bool chooseMode, chooseMap;

        public MatchSetupView(VisualElement view, Action<string, string> apply, Action back)
        {
            this.view = view;
            var config = MatchConfig.TeamDeathmatch;
            mode = view.Q<Button>("tdm");
            map = view.Q<Button>("greybox");
            confirm = view.Q<Button>("confirm");
            modeState = view.Q<Label>("mode-state");
            mapState = view.Q<Label>("map-state");
            view.Q<Label>("mode-name").text = config.Mode;
            view.Q<Label>("mode-rules").text = config.Rules;
            view.Q<Label>("map-name").text = config.Map;
            view.Q<Button>("locked-mode").SetEnabled(false);
            mode.clicked += () => { chooseMode = true; Refresh(); };
            map.clicked += () => { chooseMap = true; Refresh(); };
            confirm.clicked += () => { if (chooseMode && chooseMap) apply(config.Mode, config.Map); };
            view.Q<Button>("discard").clicked += back;
        }

        public void Show(VisualElement host, string previousMode, string previousMap)
        {
            chooseMode = previousMode == MatchConfig.TeamDeathmatch.Mode;
            chooseMap = previousMap == MatchConfig.TeamDeathmatch.Map;
            host.Add(view);
            Refresh();
        }

        void Refresh()
        {
            mode.EnableInClassList("chosen", chooseMode);
            map.EnableInClassList("chosen", chooseMap);
            modeState.text = MatchConfig.TeamDeathmatch.Format + (chooseMode ? "   /   Выбрано" : "   /   Выбрать");
            mapState.text = chooseMap ? "Выбрано" : "Выбрать карту";
            confirm.SetEnabled(chooseMode && chooseMap);
        }
    }
}
