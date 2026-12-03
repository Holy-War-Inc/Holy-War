using System;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    internal sealed class MatchSetupView
    {
        const string YardDescription = "Литейный двор. Четыре цеха вокруг погрузочной площади.";
        const string RangeDescription = "Стрельбище у ручья. Свободная тренировка.";
        readonly VisualElement view;
        readonly Button mode, map, confirm, launch;
        readonly Label modeState, mapState;
        bool chooseMode, chooseMap;
        int mapIndex;
        MatchConfig Config => MatchConfig.Supported[mapIndex];

        public MatchSetupView(VisualElement view, Action<string, string> apply, Action<string, string> start, Action back)
        {
            this.view = view;
            mode = view.Q<Button>("tdm");
            map = view.Q<Button>("greybox");
            confirm = view.Q<Button>("confirm");
            launch = view.Q<Button>("launch");
            modeState = view.Q<Label>("mode-state");
            mapState = view.Q<Label>("map-state");
            ReserveTextHeight(view.Q<Label>("mode-rules"), MatchConfig.TeamDeathmatch.Rules, MatchConfig.Practice.Rules);
            ReserveTextHeight(view.Q<Label>("map-detail"), YardDescription, RangeDescription);
            view.Q<Button>("prev-map").clicked += () => CycleMap(-1);
            view.Q<Button>("next-map").clicked += () => CycleMap(1);
            view.Q<Button>("locked-mode").SetEnabled(false);
            mode.clicked += () => { chooseMode = true; Refresh(); };
            map.clicked += () => { chooseMap = true; Refresh(); };
            confirm.clicked += () => { if (chooseMode && chooseMap) apply(Config.Mode, Config.Map); };
            launch.clicked += () => { if (chooseMode && chooseMap) start(Config.Mode, Config.Map); };
            view.Q<Button>("discard").clicked += back;
        }

        static void ReserveTextHeight(Label label, string first, string second)
        {
            var parent = label.parent;
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("reserved-copy");
            parent.Insert(parent.IndexOf(label), row);
            row.Add(label);

            foreach (string text in new[] { first, second })
            {
                var reference = new Label(text) { pickingMode = PickingMode.Ignore };
                foreach (string className in label.GetClasses()) reference.AddToClassList(className);
                reference.AddToClassList("reserved-copy-reference");
                row.Add(reference);
            }
        }

        public void Show(VisualElement host, string previousMode, string previousMap, RadioButtonGroup perspective)
        {
            var config = MatchConfig.Resolve(previousMode, previousMap) ?? MatchConfig.TeamDeathmatch;
            mapIndex = MatchConfig.Supported.IndexOf(config);
            chooseMode = previousMode == config.Mode;
            chooseMap = previousMap == config.Map;
            var options = view.Q("match-options");
            options.Clear();
            options.Add(perspective);
            host.Add(view);
            Refresh();
        }

        void CycleMap(int direction)
        {
            int mapCount = MatchConfig.Supported.Count;
            mapIndex = (mapIndex + direction + mapCount) % mapCount;
            chooseMode = chooseMap = true;
            Refresh();
        }

        void Refresh()
        {
            var config = Config;
            view.Q<Label>("mode-name").text = config.Mode;
            view.Q<Label>("mode-rules").text = config.Rules;
            view.Q<Label>("map-name").text = config.DisplayMap;
            view.Q<Label>("map-detail").text = config.IsPractice ? RangeDescription : YardDescription;
            view.Q<Label>("page").text = $"{mapIndex + 1}/{MatchConfig.Supported.Count}";
            view.Q(className: "map-art").EnableInClassList("practice-art", config.IsPractice);
            mode.EnableInClassList("chosen", chooseMode);
            map.EnableInClassList("chosen", chooseMap);
            modeState.text = config.Format + (chooseMode ? "   /   Выбрано" : "   /   Выбрать");
            mapState.text = chooseMap ? "Выбрано" : "Выбрать карту";
            confirm.SetEnabled(chooseMode && chooseMap);
            launch.SetEnabled(chooseMode && chooseMap);
        }
    }
}
