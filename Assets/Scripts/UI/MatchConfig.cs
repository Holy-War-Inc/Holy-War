using System;
using UnityEngine;

namespace HolyWar.UI
{
    // The menu and the match scene share one definition of the MVP rules.
    public sealed class MatchConfig
    {
        const string SelectionKey = "holywar.match.selection";
        public static readonly MatchConfig TeamDeathmatch = new();
        static readonly MatchConfig[] Supported = { TeamDeathmatch };

        public string ModeId => "team-deathmatch";
        public string MapId => "greybox";
        string SelectionId => $"{ModeId}/{MapId}";
        public string Mode => "Командный бой";
        public string Map => "Greybox";
        public string ScenePath => "Assets/Scenes/GreyboxMatch.unity";
        public int TeamSize => 5;
        public int ScoreLimit => 50;
        public int TimeLimitMinutes => 8;
        public string Format => $"{TeamSize} × {TeamSize}";
        public string Rules => $"Очко за устранение. Первые {ScoreLimit} очков приносят победу. Через {TimeLimitMinutes} мин побеждает лидер. При равном счёте — ничья.";

        MatchConfig() {}

        public static MatchConfig Resolve(string mode, string map) =>
            Array.Find(Supported, config => config.Mode == mode && config.Map == map);

        internal static MatchConfig LoadSelection()
        {
            string selection = PlayerPrefs.GetString(SelectionKey);
            return Array.Find(Supported, config => config.SelectionId == selection) ?? TeamDeathmatch;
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
