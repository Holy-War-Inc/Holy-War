using System.Collections;
using HolyWar.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class MenuNavigationTests
{
    static WaitForSecondsRealtime AfterTransition => new(0.20f);
    MenuRouter router;
    VisualElement root;

    [UnitySetUp]
    public IEnumerator StartAtLobby()
    {
        yield return SceneManager.LoadSceneAsync("Bootstrap");
        double deadline = Time.realtimeSinceStartupAsDouble + 10;
        while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        router = Object.FindAnyObjectByType<MenuRouter>();
        Assert.That(router, Is.Not.Null);
        root = router.GetComponent<UIDocument>().rootVisualElement;
        yield return null;
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
    }

    [UnityTest]
    public IEnumerator LobbyButtonsOpenEveryPanelAndKeepSelection()
    {
        router.SetSelection("Тестовый режим", "Карта Б");
        foreach (var screen in new[] { MenuScreen.Loadout, MenuScreen.Operator, MenuScreen.Settings, MenuScreen.Tasks, MenuScreen.Result })
        {
            var title = new[] { "Лобби", "Снаряжение", "Оператор", "Настройки", "Задания", "Результат" }[(int)screen];
            var button = root.Q("content").Query<Button>().Where(b => b.text == title).First();
            Submit(button);
            Assert.That(router.Current, Is.EqualTo(screen));
            router.Open(MenuScreen.Lobby);
            Assert.That(router.Current, Is.EqualTo(screen));
            yield return AfterTransition;
            Submit(root.Q("content").Query<Button>().Where(b => b.text == "Назад").First());
            Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
            yield return AfterTransition;
        }
        Assert.That(root.Q("content").Q<Label>().text, Does.Contain("Карта Б"));
        Assert.That(Object.FindObjectsByType<MenuRouter>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator ModalOwnsInputAndCancelUnwindsHistory()
    {
        router.Open(MenuScreen.Loadout);
        yield return AfterTransition;
        router.Open(MenuScreen.Settings);
        yield return AfterTransition;
        Assert.That(router.ShowModal("Диалог", box => box.Add(new Label("Тест"))), Is.True);
        yield return AfterTransition;
        Assert.That(router.ShowModal("Другой", _ => {}), Is.False);
        router.Open(MenuScreen.Result);
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Settings));
        Submit(root.Q<Button>("close"));
        Assert.That(router.HasModal, Is.False);
        yield return AfterTransition;
        router.ShowModal("Диалог", _ => {});
        yield return AfterTransition;
        using (var cancel = NavigationCancelEvent.GetPooled())
        {
            var focused = root.focusController.focusedElement as VisualElement;
            Assert.That(focused, Is.EqualTo(root.Q<Button>("close")));
            cancel.target = focused;
            focused.SendEvent(cancel);
        }
        Assert.That(router.HasModal, Is.False);
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Settings));
        yield return AfterTransition;
        router.Back();
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Loadout));
    }

    [Test]
    public void StatusRendererReplacesPreviousContentAndOffersRetry()
    {
        var host = new VisualElement();
        root.Add(host);
        MenuRouter.RenderState(host, ContentState.Loading, "");
        Assert.That(host.Q<Label>().text, Is.EqualTo("Загрузка…"));
        bool retried = false;
        MenuRouter.RenderState(host, ContentState.Error, "Нет соединения", () => retried = true);
        Submit(host.Q<Button>());
        Assert.That(retried, Is.True);
        MenuRouter.RenderState(host, ContentState.Empty, "");
        Assert.That(host.Q<Button>(), Is.Null);
    }

    static void Submit(Button button)
    {
        Assert.That(button, Is.Not.Null);
        using var evt = NavigationSubmitEvent.GetPooled();
        evt.target = button;
        button.SendEvent(evt);
    }
}
