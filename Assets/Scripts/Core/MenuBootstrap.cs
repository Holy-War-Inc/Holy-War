using UnityEngine;
using UnityEngine.SceneManagement;

namespace HolyWar.UI
{
    public sealed class MenuBootstrap : MonoBehaviour
    {
        void Start() => SceneManager.LoadSceneAsync("MainMenu");
    }
}
