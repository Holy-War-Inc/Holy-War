using System.Collections;
using HolyWar.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class MenuNavigationTests
{
    const string SelectionKey = "holywar.match.selection";
    static WaitForSecondsRealtime AfterTransition => new(0.20f);
    MenuRouter router;
    VisualElement root;
    string previousSelection;
    bool hadSelection;

    [UnitySetUp]
    public IEnumerator StartAtLobby()
    {
        hadSelection = PlayerPrefs.HasKey(SelectionKey);
        previousSelection = PlayerPrefs.GetString(SelectionKey);
        PlayerPrefs.DeleteKey(SelectionKey);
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

    [TearDown]
    public void RestorePreferences()
    {
        if (hadSelection) PlayerPrefs.SetString(SelectionKey, previousSelection);
        else PlayerPrefs.DeleteKey(SelectionKey);
        PlayerPrefs.Save();
    }

    [UnityTest]
    public IEnumerator DefaultSelectionIsReadyImmediatelyAndReplacesUnavailableSelection()
    {
        var config = MatchConfig.TeamDeathmatch;
        Assert.That(router.Mode, Is.EqualTo(config.Mode));
        Assert.That(router.Map, Is.EqualTo(config.Map));
        Assert.That(root.Q<Button>("launch").enabledSelf, Is.True);

        PlayerPrefs.SetString(SelectionKey, "removed-mode/removed-map");
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var reloaded = Object.FindAnyObjectByType<MenuRouter>();
        Assert.That(reloaded.Mode, Is.EqualTo(config.Mode));
        Assert.That(reloaded.Map, Is.EqualTo(config.Map));
        var launch = reloaded.GetComponent<UIDocument>().rootVisualElement.Q<Button>("launch");
        Assert.That(launch.enabledSelf, Is.True);
        Submit(launch);
        yield return AwaitScene("GreyboxMatch");
        Assert.That(MatchConfig.Active, Is.SameAs(config));
    }

    [UnityTest]
    public IEnumerator ThirdPersonSelectionPersistsAndReachesArena()
    {
        const string key = "holywar.match.thirdPerson";
        bool hadView = PlayerPrefs.HasKey(key);
        int previous = PlayerPrefs.GetInt(key);
        try
        {
            var group = root.Q<RadioButtonGroup>("perspective");
            group.value = 1;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.That(root.Q<RadioButtonGroup>("perspective").value, Is.EqualTo(1));
            Submit(root.Q<Button>("launch"));
            yield return AwaitScene("GreyboxMatch");
            var motor = Object.FindAnyObjectByType<HolyWar.Gameplay.FighterMotor>();
            Assert.That(motor.GetComponentInChildren<Renderer>().enabled, Is.True);
            Assert.That(Vector3.Distance(Camera.main.transform.position, motor.transform.position + Vector3.up * motor.EyeHeight), Is.GreaterThan(.3f));
        }
        finally
        {
            if (hadView) PlayerPrefs.SetInt(key, previous);
            else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    [UnityTest]
    public IEnumerator LobbyButtonsOpenEveryPanelAndKeepSelection()
    {
        router.SetSelection("Тестовый режим", "Карта Б");
        foreach (var screen in new[] { MenuScreen.Loadout, MenuScreen.Operator, MenuScreen.Tasks, MenuScreen.Result })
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
        Submit(root.Q("content").Query<Button>().Where(b => b.text == "Настройки").First());
        Assert.That(router.HasModal, Is.True);
        yield return AfterTransition;
        Submit(root.Q<Button>("close"));
        Assert.That(root.Q<Label>("launch-title").text, Does.Contain("Карта Б"));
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

    [UnityTest]
    public IEnumerator DraftRequiresBothChoicesAndBackDiscardsIt()
    {
        router.SetSelection(null, null);
        Assert.That(root.Q<Button>("launch").enabledSelf, Is.False);
        Submit(root.Q<Button>("edit-match"));
        yield return AfterTransition;
        Assert.That(root.Q<Button>("locked-mode").enabledInHierarchy, Is.False);
        var confirm = root.Q<Button>("confirm");
        Assert.That(confirm.enabledInHierarchy, Is.False);
        Submit(root.Q<Button>("tdm"));
        Assert.That(confirm.enabledInHierarchy, Is.False);
        Submit(root.Q<Button>("greybox"));
        Assert.That(confirm.enabledInHierarchy, Is.True);
        Submit(root.Q<Button>("discard"));
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
        Assert.That(router.Mode, Is.Null);
        Assert.That(router.Map, Is.Null);
        Assert.That(root.Q<Button>("launch").enabledSelf, Is.False);
        Assert.That(PlayerPrefs.HasKey(SelectionKey), Is.False);

        foreach (var pair in new[] { ("Контроль точек", "Greybox"), ("Командный бой", "Другая карта") })
        {
            router.SetSelection(pair.Item1, pair.Item2);
            Assert.That(root.Q<Button>("launch").enabledSelf, Is.False);
        }
    }

    [UnityTest]
    public IEnumerator ConfirmedSelectionReachesMatchSceneAndReturnsToLobby()
    {
        router.SetSelection(null, null);
        Submit(root.Q<Button>("edit-match"));
        yield return AfterTransition;
        Submit(root.Q<Button>("greybox"));
        Submit(root.Q<Button>("tdm"));
        Submit(root.Q<Button>("confirm"));
        var config = MatchConfig.TeamDeathmatch;
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
        Assert.That(root.Q<Label>("launch-title").text, Does.Contain(config.Mode).And.Contain(config.Map));
        Assert.That(PlayerPrefs.GetString(SelectionKey), Is.EqualTo($"{config.ModeId}/{config.MapId}"));
        yield return SceneManager.LoadSceneAsync("MainMenu");
        router = Object.FindAnyObjectByType<MenuRouter>();
        root = router.GetComponent<UIDocument>().rootVisualElement;
        Assert.That(root.Q<Label>("launch-title").text, Does.Contain(config.Mode).And.Contain(config.Map));
        Submit(root.Q<Button>("edit-match"));
        Assert.That(root.Q<Button>("confirm").enabledSelf, Is.True);
        Assert.That(root.Q<Button>("tdm").ClassListContains("chosen"), Is.True);
        Assert.That(root.Q<Button>("greybox").ClassListContains("chosen"), Is.True);
        yield return AfterTransition;
        Submit(root.Q<Button>("discard"));
        yield return AfterTransition;
        Submit(root.Q<Button>("launch"));
        yield return AwaitScene("GreyboxMatch");
        Assert.That(MatchConfig.Active, Is.SameAs(config));
        var briefing = Object.FindAnyObjectByType<MatchArrival>().GetComponent<UIDocument>().rootVisualElement;
        Assert.That(briefing.Q<Label>("arrival-mode").text, Does.Contain(config.Mode).And.Contain(config.Format));
        Submit(briefing.Q<Button>("return-lobby"));
        yield return AwaitScene("MainMenu");
        router = Object.FindAnyObjectByType<MenuRouter>();
        Assert.That(router.Mode, Is.EqualTo(config.Mode));
        Assert.That(router.Map, Is.EqualTo(config.Map));
    }

    static IEnumerator AwaitScene(string scene)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 10;
        while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
        yield return null;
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
