using System.Collections;
using HolyWar.Gameplay;
using HolyWar.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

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
        Assert.That(root.Q<Button>("edit-match").enabledSelf, Is.True);

        PlayerPrefs.SetString(SelectionKey, "removed-mode/removed-map");
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var reloaded = Object.FindAnyObjectByType<MenuRouter>();
        Assert.That(reloaded.Mode, Is.EqualTo(config.Mode));
        Assert.That(reloaded.Map, Is.EqualTo(config.Map));
        root = reloaded.GetComponent<UIDocument>().rootVisualElement;
        Submit(root.Q<Button>("edit-match"));
        Assert.That(reloaded.Current, Is.EqualTo(MenuScreen.MatchSetup));
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainMenu"));
        yield return AfterTransition;
        var launch = root.Q<Button>("launch");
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
            Submit(root.Q<Button>("edit-match"));
            yield return AfterTransition;
            var group = root.Q<RadioButtonGroup>("perspective");
            group.value = 1;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Submit(root.Q<Button>("edit-match"));
            yield return AfterTransition;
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
        Assert.That(root.Q<Label>("launch-map"), Is.Null);
        Assert.That(root.Q<Label>("launch-title"), Is.Null);
        var footer = root.Q("lobby-footer");
        Assert.That(footer.Q<Button>("nav-store").enabledInHierarchy, Is.False);
        Assert.That(footer.Q<Button>("nav-store").Q<Label>(className: "nav-soon").text, Is.EqualTo("Скоро"));
        Assert.That(footer.Q<Button>("nav-home").ClassListContains("nav-current"), Is.True);
        Assert.That(footer.Query(className: "nav-icon").ToList(), Has.Count.EqualTo(5));
        Assert.That(root.Q("lobby-profile").Query<Button>().Where(b => b.text == "+").First().enabledInHierarchy, Is.False);
        foreach (var key in new[] { "shortcut-pass", "shortcut-season" })
        {
            var locked = root.Q<Button>(key);
            Assert.That(locked.enabledInHierarchy, Is.False);
            Assert.That(locked.Q<Label>(className: "nav-soon").text, Is.EqualTo("Скоро"));
        }
        foreach (var (screen, tab) in new[] { (MenuScreen.Loadout, "nav-loadout"), (MenuScreen.Operator, "nav-operator"), (MenuScreen.Tasks, "nav-tasks") })
        {
            Submit(footer.Q<Button>(tab));
            Assert.That(router.Current, Is.EqualTo(screen));
            router.Open(MenuScreen.Lobby);
            Assert.That(router.Current, Is.EqualTo(screen));
            yield return AfterTransition;
            Submit(root.Q("content").Query<Button>().Where(b => b.text == "Назад").First());
            Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
            yield return AfterTransition;
        }

        foreach (var (key, title) in new[] { ("shortcut-events", "События"), ("notices", "Увед.") })
        {
            var button = root.Q<Button>(key);
            Submit(button);
            Assert.That(router.HasModal, Is.True, title);
            yield return AfterTransition;
            Submit(root.Q<Button>("close"));
            Assert.That(router.HasModal, Is.False, title);
            yield return AfterTransition;
        }
        Assert.That(root.Q<Button>("notices").ClassListContains("unread"), Is.False);
        Submit(root.Q<Button>("shortcut-tasks"));
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Tasks));
        yield return AfterTransition;
        router.Back();
        yield return AfterTransition;
        var settings = root.Q("header").Q<Button>("open-settings");
        Assert.That(root.Q("content").Query<Button>().Where(b => b.text == "Настройки").First(), Is.Null);
        Submit(settings);
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Settings));
        yield return AfterTransition;
        Submit(root.Q<Button>("back-settings"));
        yield return AfterTransition;
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
        Assert.That(settings.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        Assert.That(router.Map, Is.EqualTo("Карта Б"));
        Assert.That(Object.FindObjectsByType<MenuRouter>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator CameraSensitivityPersistsAndChangesBothAxesInMatch()
    {
        const string xKey = "holywar.camera.sensitivityX";
        const string yKey = "holywar.camera.sensitivityY";
        bool hadX = PlayerPrefs.HasKey(xKey), hadY = PlayerPrefs.HasKey(yKey);
        float previousX = PlayerPrefs.GetFloat(xKey), previousY = PlayerPrefs.GetFloat(yKey);
        try
        {
            PlayerPrefs.SetFloat(xKey, .75f);
            PlayerPrefs.SetFloat(yKey, 1.25f);
            Submit(root.Q<Button>("open-settings"));
            var x = root.Q<SliderInt>("sensitivity-x");
            var y = root.Q<SliderInt>("sensitivity-y");
            Assert.That(x.value, Is.EqualTo(75));
            Assert.That(y.value, Is.EqualTo(125));
            Submit(root.Q<Button>("reset-sensitivity"));
            Assert.That(x.value, Is.EqualTo(100));
            Assert.That(y.value, Is.EqualTo(100));
            x.value = 200;
            y.value = 50;
            Assert.That(root.Q<Label>("sensitivity-x-value").text, Is.EqualTo("200%"));
            Assert.That(root.Q<Label>("sensitivity-y-value").text, Is.EqualTo("50%"));
            yield return AfterTransition;
            Submit(root.Q<Button>("back-settings"));
            yield return SceneManager.LoadSceneAsync("MainMenu");
            root = Object.FindAnyObjectByType<MenuRouter>().GetComponent<UIDocument>().rootVisualElement;
            Submit(root.Q<Button>("open-settings"));
            Assert.That(root.Q<SliderInt>("sensitivity-x").value, Is.EqualTo(200));
            Assert.That(root.Q<SliderInt>("sensitivity-y").value, Is.EqualTo(50));
            yield return AfterTransition;
            Submit(root.Q<Button>("back-settings"));
            yield return AfterTransition;
            Submit(root.Q<Button>("edit-match"));
            yield return AfterTransition;
            Submit(root.Q<Button>("launch"));
            yield return AwaitScene("GreyboxMatch");

            var camera = Camera.main.transform;
            Vector3 before = camera.eulerAngles;
            Object.FindAnyObjectByType<GreyboxArena>().Control(Vector2.zero, new Vector2(10, 10), false, 0, 0);
            Vector3 after = camera.eulerAngles;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(before.y, after.y)), Is.EqualTo(20).Within(.05f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(before.x, after.x)), Is.EqualTo(5).Within(.05f));
        }
        finally
        {
            if (hadX) PlayerPrefs.SetFloat(xKey, previousX);
            else PlayerPrefs.DeleteKey(xKey);
            if (hadY) PlayerPrefs.SetFloat(yKey, previousY);
            else PlayerPrefs.DeleteKey(yKey);
            PlayerPrefs.Save();
        }
    }

    [UnityTest]
    public IEnumerator FighterTurnsWithMouseAndTouchDrags()
    {
        yield return AfterTransition;
        var stage = router.transform.Find("Площадка оператора");
        var model = stage.Find("Multicam(Clone)") ?? stage.Find("MulticamArmored(Clone)");
        var fighter = model.GetComponentInChildren<MeshRenderer>();
        Vector2 center = Camera.main.WorldToScreenPoint(fighter.bounds.center);
        Vector2 offset = Vector2.right * (Screen.width * .2f);
        var mouse = InputSystem.AddDevice<Mouse>();
        var touchscreen = InputSystem.AddDevice<Touchscreen>();
        WaitForSecondsRealtime InputUpdate() => new(.08f);
        try
        {
            float lowest = model.localPosition.y;
            float highest = lowest;
            for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;)
            {
                yield return InputUpdate();
                lowest = Mathf.Min(lowest, model.localPosition.y);
                highest = Mathf.Max(highest, model.localPosition.y);
            }
            Assert.That(highest - lowest, Is.GreaterThan(.003f), "Idle animation");
            center = Camera.main.WorldToScreenPoint(fighter.bounds.center);
            var initial = model.rotation;
            MouseAt(center, false);
            yield return InputUpdate();
            MouseAt(center, true);
            yield return InputUpdate();
            MouseAt(center + offset, true);
            yield return InputUpdate();
            Assert.That(Quaternion.Angle(initial, model.rotation), Is.GreaterThan(30f), "Mouse drag");
            MouseAt(center + offset, false);
            yield return InputUpdate();
            var afterMouse = model.rotation;
            MouseAt(center, false);
            yield return InputUpdate();
            Assert.That(Quaternion.Angle(afterMouse, model.rotation), Is.LessThan(.1f), "Mouse button released");

            router.Open(MenuScreen.Operator);
            yield return AfterTransition;
            Assert.That(router.Current, Is.EqualTo(MenuScreen.Operator));
            TouchAt(center, UnityEngine.InputSystem.TouchPhase.Began);
            yield return InputUpdate();
            TouchAt(center - offset, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return InputUpdate();
            Assert.That(Quaternion.Angle(afterMouse, model.rotation), Is.GreaterThan(30f), "Touch drag");
            TouchAt(center - offset, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return InputUpdate();
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(touchscreen);
        }

        void MouseAt(Vector2 point, bool pressed) =>
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left, pressed));

        void TouchAt(Vector2 point, UnityEngine.InputSystem.TouchPhase phase) =>
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = 1, position = point, phase = phase });
    }

    [UnityTest]
    public IEnumerator OperatorSkinUpdatesLobbyAndSurvivesSceneReload()
    {
        const string key = "holywar.operator.armoredMulticam";
        bool hadSkin = PlayerPrefs.HasKey(key);
        int previousSkin = PlayerPrefs.GetInt(key);
        try
        {
            Submit(root.Q<Button>("nav-operator"));
            Assert.That(router.Current, Is.EqualTo(MenuScreen.Operator));
            var uniform = root.Q<Button>("skin-multicam");
            var armor = root.Q<Button>("skin-multicam-armored");
            Submit(uniform);
            Assert.That(uniform.ClassListContains("chosen"), Is.True);
            Assert.That(HasSkin(router, "Multicam"), Is.True);
            Submit(armor);
            Assert.That(armor.ClassListContains("chosen"), Is.True);
            Assert.That(uniform.ClassListContains("chosen"), Is.False);
            Assert.That(HasSkin(router, "MulticamArmored"), Is.True);
            Assert.That(HasSkin(router, "Multicam"), Is.False);
            yield return AfterTransition;
            Submit(root.Q("content").Query<Button>().Where(b => b.text == "Назад").First());
            Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
            Assert.That(HasSkin(router, "MulticamArmored"), Is.True);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            Assert.That(HasSkin(Object.FindAnyObjectByType<MenuRouter>(), "MulticamArmored"), Is.True);
        }
        finally
        {
            if (hadSkin) PlayerPrefs.SetInt(key, previousSkin);
            else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    static bool HasSkin(MenuRouter menu, string model)
    {
        var skin = menu.transform.Find("Площадка оператора/" + model + "(Clone)");
        return skin && skin.gameObject.activeInHierarchy && skin.GetComponentInChildren<MeshRenderer>();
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
    public IEnumerator PagingMapsKeepsControlsInPlaceAtWideAndCompactWidths()
    {
        Submit(root.Q<Button>("edit-match"));
        var stage = root.Q(className: "stage");
        var next = root.Q<Button>("next-map");
        var previous = root.Q<Button>("prev-map");
        var page = root.Q<Label>("page");
        var controls = new[] { next, previous, root.Q<Button>("locked-mode"), root.Q<Button>("confirm") };
        // UI Toolkit rounds geometry to render pixels at fractional panel scales.
        float pixel = root.layout.height / Screen.height + .01f;
        foreach (int width in new[] { 900, 460 })
        {
            stage.style.width = width;
            root.EnableInClassList("compact", width < 610);
            yield return null;
            yield return null;
            var initial = System.Array.ConvertAll(controls, button => button.worldBound);
            string originalMap = root.Q<Label>("map-name").text;
            Assert.That(page.text, Is.EqualTo("1/2"));
            foreach (var (arrow, expectedPage) in new[] { (next, "2/2"), (next, "1/2"), (previous, "2/2"), (previous, "1/2") })
            {
                Submit(arrow);
                yield return null;
                yield return null;
                for (int i = 0; i < controls.Length; i++)
                {
                    var current = controls[i].worldBound;
                    string context = $"{width}px / {controls[i].name}";
                    Assert.That(current.x, Is.EqualTo(initial[i].x).Within(pixel), context);
                    Assert.That(current.y, Is.EqualTo(initial[i].y).Within(pixel), context);
                    Assert.That(current.width, Is.EqualTo(initial[i].width).Within(pixel), context);
                    Assert.That(current.height, Is.EqualTo(initial[i].height).Within(pixel), context);
                }
                Assert.That(page.text, Is.EqualTo(expectedPage));
                Assert.That(root.Q<Label>("map-name").text == originalMap, Is.EqualTo(expectedPage == "1/2"));
            }
        }
    }

    [UnityTest]
    public IEnumerator DraftRequiresBothChoicesAndBackDiscardsIt()
    {
        router.SetSelection(null, null);
        Assert.That(root.Q<Button>("launch"), Is.Null);
        Submit(root.Q<Button>("edit-match"));
        yield return AfterTransition;
        Assert.That(root.Q<Button>("locked-mode").enabledInHierarchy, Is.False);
        var confirm = root.Q<Button>("confirm");
        Assert.That(confirm.enabledInHierarchy, Is.False);
        Assert.That(root.Q<Button>("launch").enabledInHierarchy, Is.False);
        Submit(root.Q<Button>("tdm"));
        Assert.That(confirm.enabledInHierarchy, Is.False);
        Submit(root.Q<Button>("greybox"));
        Assert.That(confirm.enabledInHierarchy, Is.True);
        Assert.That(root.Q<Button>("launch").enabledInHierarchy, Is.True);
        Submit(root.Q<Button>("discard"));
        Assert.That(router.Current, Is.EqualTo(MenuScreen.Lobby));
        Assert.That(router.Mode, Is.Null);
        Assert.That(router.Map, Is.Null);
        Assert.That(root.Q<Button>("launch"), Is.Null);
        Assert.That(PlayerPrefs.HasKey(SelectionKey), Is.False);

        foreach (var pair in new[] { ("Контроль точек", "Greybox"), ("Командный бой", "Другая карта") })
        {
            router.SetSelection(pair.Item1, pair.Item2);
            Assert.That(root.Q<Button>("launch"), Is.Null);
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
        Assert.That(router.Mode, Is.EqualTo(config.Mode));
        Assert.That(router.Map, Is.EqualTo(config.Map));
        Assert.That(PlayerPrefs.GetString(SelectionKey), Is.EqualTo($"{config.ModeId}/{config.MapId}"));
        yield return SceneManager.LoadSceneAsync("MainMenu");
        router = Object.FindAnyObjectByType<MenuRouter>();
        root = router.GetComponent<UIDocument>().rootVisualElement;
        Assert.That(router.Mode, Is.EqualTo(config.Mode));
        Assert.That(router.Map, Is.EqualTo(config.Map));
        Submit(root.Q<Button>("edit-match"));
        Assert.That(root.Q<Button>("confirm").enabledSelf, Is.True);
        Assert.That(root.Q<Button>("tdm").ClassListContains("chosen"), Is.True);
        Assert.That(root.Q<Button>("greybox").ClassListContains("chosen"), Is.True);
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
