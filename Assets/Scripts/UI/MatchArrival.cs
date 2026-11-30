using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchArrival : MonoBehaviour
    {
        Button back;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            var config = MatchConfig.Active;
            root.Q<Label>("arrival-map").text = config?.Map ?? MatchConfig.TeamDeathmatch.Map;
            root.Q<Label>("arrival-mode").text = config == null ? "Карта открыта напрямую." :
                $"{config.Mode}   /   {config.Format}   ·   До {config.ScoreLimit} очков за {config.TimeLimitMinutes} мин";
            back = root.Q<Button>("return-lobby");
            back.clicked += ReturnToLobby;
            back.Focus();
        }

        void OnDisable() => back.clicked -= ReturnToLobby;

        void ReturnToLobby()
        {
            if (!back.enabledSelf) return;
            back.SetEnabled(false);
            SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}
