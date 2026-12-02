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
        MatchConfig config;

        public MatchSetupView(VisualElement view, Action<string, string> apply, Action back)
        {
            this.view = view;
            config = MatchConfig.TeamDeathmatch;
            mode = view.Q<Button>("tdm");
            map = view.Q<Button>("greybox");
            confirm = view.Q<Button>("confirm");
            modeState = view.Q<Label>("mode-state");
            mapState = view.Q<Label>("map-state");
            view.Q<Button>("prev-map").clicked += CycleMap;
            view.Q<Button>("next-map").clicked += CycleMap;
            view.Q<Button>("locked-mode").SetEnabled(false);
            mode.clicked += () => { chooseMode = true; Refresh(); };
            map.clicked += () => { chooseMap = true; Refresh(); };
            confirm.clicked += () => { if (chooseMode && chooseMap) apply(config.Mode, config.Map); };
            view.Q<Button>("discard").clicked += back;
        }

        public void Show(VisualElement host, string previousMode, string previousMap)
        {
            config = MatchConfig.Resolve(previousMode, previousMap) ?? MatchConfig.TeamDeathmatch;
            chooseMode = previousMode == config.Mode;
            chooseMap = previousMap == config.Map;
            host.Add(view);
            Refresh();
        }

        void CycleMap()
        {
            config = config.IsPractice ? MatchConfig.TeamDeathmatch : MatchConfig.Practice;
            chooseMode = chooseMap = true;
            Refresh();
        }

        void Refresh()
        {
            view.Q<Label>("mode-name").text = config.Mode;
            view.Q<Label>("mode-rules").text = config.Rules;
            view.Q<Label>("map-name").text = config.Map;
            view.Q<Label>("map-detail").text = config.IsPractice ? "Стрельбище у ручья. Свободная тренировка." : "Литейный двор. Четыре цеха вокруг погрузочной площади.";
            view.Q<Label>("page").text = config.IsPractice ? "02 / 02" : "01 / 02";
            view.Q(className: "map-art").style.display = config.IsPractice ? DisplayStyle.None : DisplayStyle.Flex;
            mode.EnableInClassList("chosen", chooseMode);
            map.EnableInClassList("chosen", chooseMap);
            modeState.text = config.Format + (chooseMode ? "   /   Выбрано" : "   /   Выбрать");
            mapState.text = chooseMap ? "Выбрано" : "Выбрать карту";
            confirm.SetEnabled(chooseMode && chooseMap);
        }
    }
}
