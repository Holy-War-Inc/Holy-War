using System;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;

namespace HolyWar.UI
{
    // The menu and the match scene share one definition of the MVP rules.
    public sealed class MatchConfig
    {
        const string SelectionKey = "holywar.match.selection";
        public static readonly MatchConfig TeamDeathmatch = new(false);
        public static readonly MatchConfig Practice = new(true);
        internal static readonly ReadOnlyCollection<MatchConfig> Supported =
            Array.AsReadOnly(new[] { TeamDeathmatch, Practice });
        public bool IsPractice { get; }

        public string ModeId => IsPractice ? "practice" : "team-deathmatch";
        public string MapId => IsPractice ? "range" : "greybox";
        string SelectionId => $"{ModeId}/{MapId}";
        public string Mode => IsPractice ? "Тренировка" : "Командный бой";
        public string Map => IsPractice ? "Долина ручья" : "Greybox";
        public string DisplayMap => IsPractice ? Map : "Литейный двор";
        public string ScenePath => IsPractice ? "Assets/Scenes/TestRange.unity" : "Assets/Scenes/GreyboxMatch.unity";
        public int TeamSize => 5;
        public int ScoreLimit => 50;
        public int TimeLimitMinutes => 8;
        public string Format => IsPractice ? "Соло" : $"{TeamSize} × {TeamSize}";
        public string Rules => IsPractice ? "Свободная практика с мишенями и проверкой грунта." : $"Очко за устранение. Первые {ScoreLimit} очков приносят победу. Через {TimeLimitMinutes} мин побеждает лидер. При равном счёте — ничья.";

        MatchConfig(bool practice) => IsPractice = practice;

        const string ViewKey = "holywar.match.thirdPerson";
        public static bool ThirdPerson => PlayerPrefs.GetInt(ViewKey) == 1;

        internal static void SelectThirdPerson(bool value)
        {
            PlayerPrefs.SetInt(ViewKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static MatchConfig Resolve(string mode, string map) =>
            Supported.FirstOrDefault(config => config.Mode == mode && config.Map == map);

        internal static MatchConfig LoadSelection()
        {
            string selection = PlayerPrefs.GetString(SelectionKey);
            return Supported.FirstOrDefault(config => config.SelectionId == selection) ?? TeamDeathmatch;
        }

        internal void SaveSelection()
        {
            PlayerPrefs.SetString(SelectionKey, SelectionId);
            PlayerPrefs.Save();
        }

        public static MatchConfig Active { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() => Active = null;
    }
}
