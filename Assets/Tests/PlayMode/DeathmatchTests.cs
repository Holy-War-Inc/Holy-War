using System.Collections;
using HolyWar.Gameplay;
using HolyWar.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class DeathmatchTests
{
    [TestCase(0, MatchOutcome.Victory)]
    [TestCase(1, MatchOutcome.Defeat)]
    public void DecidingEliminationFreezesScoreAndClock(int attacker, MatchOutcome expected)
    {
        var match = new Deathmatch(1, 1, 60);
        Assert.That(match.Phase, Is.EqualTo(MatchPhase.Loading));
        match.Start();
        Eliminate(match, attacker);
        float elapsed = match.Elapsed;
        match.Advance(100);
        Assert.That(match.Shoot(attacker, 1 - attacker), Is.False);
        Assert.That(match.Phase, Is.EqualTo(MatchPhase.Completed));
        Assert.That(match.Outcome, Is.EqualTo(expected));
        Assert.That(match.Elapsed, Is.EqualTo(elapsed));
        Assert.That(match.Kills, Is.EqualTo(match.Allies));
        Assert.That(match.Deaths, Is.EqualTo(match.Enemies));
    }

    [TestCase(-1, MatchOutcome.Draw)]
    [TestCase(0, MatchOutcome.Victory)]
    [TestCase(1, MatchOutcome.Defeat)]
    public void TimeoutIncludesDownTimeAndUsesTeamScores(int attacker, MatchOutcome expected)
    {
        var match = new Deathmatch(1, 5, 30);
        match.Start();
        if (attacker >= 0) Eliminate(match, attacker);
        match.Advance(100);
        Assert.That(match.Elapsed, Is.EqualTo(30));
        Assert.That(match.Phase, Is.EqualTo(MatchPhase.Completed));
        Assert.That(match.Outcome, Is.EqualTo(expected));
    }

    [Test]
    public void DeadPlayerRespawnsOnceAndCannotScoreWhileDown()
    {
        var match = new Deathmatch(1, 5, 60);
        match.Start();
        Eliminate(match, 1);
        Assert.That(match.Phase, Is.EqualTo(MatchPhase.PlayerDown));
        Assert.That(match.Shoot(0, 1), Is.False);
        match.Advance(Deathmatch.RespawnDelay);
        Assert.That(match.Phase, Is.EqualTo(MatchPhase.InProgress));
        Assert.That(match[0].Health, Is.EqualTo(Deathmatch.MaxHealth));
        Assert.That(match.Deaths, Is.EqualTo(1));
    }

    static void Eliminate(Deathmatch match, int attacker)
    {
        for (int i = 0; i < Deathmatch.MaxHealth; i++)
        {
            match.Advance(3);
            Assert.That(match.Shoot(attacker, attacker), Is.False);
            Assert.That(match.Shoot(attacker, 1 - attacker), Is.True);
            Assert.That(match.Shoot(attacker, 1 - attacker), Is.False);
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [Test]
    public void DeveloperInvulnerabilityBlocksDamageAndCanBeDisabled()
    {
        var match = new Deathmatch(1, 5, 60);
        match.Start();
        match.DeveloperInvulnerable = true;
        match.Advance(3);
        Assert.That(match.Shoot(1, 0), Is.True);
        Assert.That(match[0].Health, Is.EqualTo(Deathmatch.MaxHealth));
        Assert.That(match.Enemies, Is.Zero);

        match.DeveloperInvulnerable = false;
        match.Advance(3);
        Assert.That(match.Shoot(1, 0), Is.True);
        Assert.That(match[0].Health, Is.EqualTo(Deathmatch.MaxHealth - 1));
        match.DeveloperHealPlayer();
        Assert.That(match[0].Health, Is.EqualTo(Deathmatch.MaxHealth));
    }

    [UnityTest]
    public IEnumerator DeveloperMenuLaunchesMatchAndExercisesRespawnAndResults()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var router = Object.FindAnyObjectByType<MenuRouter>();
        router.SetSelection(null, null);
        var root = router.GetComponent<UIDocument>().rootVisualElement;
        Assert.That(root.Q<Button>("launch").enabledSelf, Is.False);
        Submit(root.Q<Button>("dev-menu"));
        Assert.That(router.HasModal, Is.True);
        yield return new WaitForSecondsRealtime(.2f);
        Submit(root.Q<Button>("dev-launch"));
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "GreyboxMatch");

        root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        yield return WaitFor(() => !string.IsNullOrEmpty(root.Q<Label>("clock").text));
        var trigger = root.Q<Button>("dev-menu");
        var overlay = root.Q("dev-overlay");
        var arena = Object.FindAnyObjectByType<GreyboxArena>();
        var player = arena.transform.Find("Игрок").gameObject;
        Submit(trigger);
        Assert.That(overlay.ClassListContains("match-hidden"), Is.False);
        Assert.That(root.Q("arena").enabledInHierarchy, Is.False);
        string clock = root.Q<Label>("clock").text;
        yield return new WaitForSecondsRealtime(1.1f);
        Assert.That(root.Q<Label>("clock").text, Is.EqualTo(clock));

        Submit(overlay.Q<Button>("dev-invulnerability"));
        Submit(overlay.Q<Button>("dev-down"));
        Assert.That(root.Q<Label>("status").text, Does.Contain("Возрождение"));
        Assert.That(player.activeSelf, Is.False);
        Submit(overlay.Q<Button>("dev-respawn"));
        Assert.That(player.activeSelf, Is.True);
        Assert.That(root.Q<Label>("status").text, Does.StartWith("Здоровье 3/3"));
        Submit(overlay.Q<Button>("dev-close"));
        Assert.That(root.Q("arena").enabledInHierarchy, Is.True);
        Submit(trigger);
        Submit(overlay.Q<Button>("dev-allies"));
        Submit(overlay.Q<Button>("dev-allies"));
        Submit(overlay.Q<Button>("dev-timeout"));
        Assert.That(overlay.ClassListContains("match-hidden"), Is.True);
        Assert.That(root.Q<Label>("outcome").text, Is.EqualTo("Победа"));

        Submit(root.Q<Button>("retry"));
        yield return WaitFor(() => arena == null);
        root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        yield return WaitFor(() => root.Q<Label>("score").text?.StartsWith("0  :  0") == true);
        Submit(root.Q<Button>("dev-menu"));
        Assert.That(root.Q<Button>("dev-invulnerability").text, Does.EndWith("выкл."));
    }
#endif

    [UnityTest]
    public IEnumerator PointerAttackResultReplayAndExit()
    {
        yield return SceneManager.LoadSceneAsync("GreyboxMatch");
        var arena = Object.FindAnyObjectByType<GreyboxArena>();
        var hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        var field = hud.Q("arena");
        yield return WaitFor(() => hud.Q<Label>("clock").text?.Contains(":") == true);

        Transform target = arena.transform.Find("Бот 5");
        // Place the pair in a clear aisle for this pointer test. The actual spawns are screened.
        var motor = arena.GetComponentInChildren<FighterMotor>();
        motor.Body.enabled = false;
        motor.transform.position = new Vector3(-21, .03f, -3);
        motor.Body.enabled = true;
        var enemy = target.GetComponent<UnityEngine.AI.NavMeshAgent>();
        enemy.Warp(new Vector3(-21, .9f, 1));
        enemy.isStopped = true;
        Physics.SyncTransforms();
        yield return null;
        for (int i = 0; i < Deathmatch.MaxHealth; i++)
        {
            var p = Camera.main.WorldToViewportPoint(target.position);
            var local = new Vector2(p.x * field.layout.width, (1 - p.y) * field.layout.height);
            using var press = PointerDownEvent.GetPooled(new Event {
                type = EventType.MouseDown, button = 0, mousePosition = field.LocalToWorld(local)
            });
            press.target = field;
            field.SendEvent(press);
            using var release = PointerUpEvent.GetPooled(new Event {
                type = EventType.MouseUp, button = 0, mousePosition = field.LocalToWorld(local)
            });
            release.target = field;
            field.SendEvent(release);
            yield return new WaitForSeconds(.35f);
        }
        Assert.That(target.gameObject.activeSelf, Is.False);
        Assert.That(hud.Q<Label>("score").text, Does.StartWith("1  :"));
        // Advance the live arena with normal simulation steps to play out both teams.
        for (int step = 0; step < 2000; step++) arena.Step(.25f);
        yield return WaitFor(() => !hud.Q("result").ClassListContains("match-hidden"));
        Assert.That(hud.Q<Label>("summary").text, Does.Contain("Убийства 1"));
        Submit(hud.Q<Button>("retry"));
        yield return WaitFor(() => arena == null);
        Assert.That(Object.FindObjectsByType<GreyboxArena>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
        hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        yield return WaitFor(() => hud.Q<Label>("score").text?.StartsWith("0  :  0") == true);
        Assert.That(hud.Q("result").ClassListContains("match-hidden"), Is.True);
        Submit(hud.Q<Button>("return-lobby"));
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu");
        Assert.That(Object.FindAnyObjectByType<GreyboxArena>(), Is.Null);
        Assert.That(Object.FindAnyObjectByType<MenuRouter>().Current, Is.EqualTo(MenuScreen.Lobby));
    }

    static IEnumerator WaitFor(System.Func<bool> condition)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 10;
        while (!condition() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        Assert.That(condition(), Is.True);
    }

    static void Submit(Button button)
    {
        using var submit = NavigationSubmitEvent.GetPooled();
        submit.target = button;
        button.SendEvent(submit);
    }
}
