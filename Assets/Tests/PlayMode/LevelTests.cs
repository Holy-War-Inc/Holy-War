using System.Collections;
using HolyWar.Gameplay;
using HolyWar.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class LevelTests
{
    static void Submit(Button button)
    {
        using var submit = NavigationSubmitEvent.GetPooled();
        submit.target = button;
        button.SendEvent(submit);
    }

    [UnityTest]
    public IEnumerator SpawnsAreScreenedAndRoutesReachBothFlagsAndInteriors()
    {
        yield return SceneManager.LoadSceneAsync("GreyboxMatch");
        var map = Object.FindAnyObjectByType<MatchLayout>();
        Assert.That(map.groundDamage, Is.EqualTo(GroundDamageRule.Fixed));
        foreach (var south in map.southSpawns)
        foreach (var north in map.northSpawns)
            Assert.That(Physics.Linecast(south.position + Vector3.up * 1.5f, north.position + Vector3.up * 1.5f), Is.True);
        var path = new NavMeshPath();
        foreach (var station in map.crossroads)
        foreach (var flag in map.flagBases)
        {
            Assert.That(NavMesh.CalculatePath(flag.position, station.position, NavMesh.AllAreas, path), Is.True);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        }
        foreach (int side in new[]{-1,1})
        foreach (int end in new[]{-1,1})
        {
            var inside = new Vector3(side * 15 - 2, 0, end * 7.4f);
            Assert.That(NavMesh.CalculatePath(map.southSpawns[0].position, inside, NavMesh.AllAreas, path), Is.True);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        }
    }

    [UnityTest]
    public IEnumerator TwoFingersCanWalkAndTurnTogether()
    {
        yield return SceneManager.LoadSceneAsync("TestRange");
        var session = Object.FindAnyObjectByType<PracticeSession>();
        yield return null;
        var screen = InputSystem.AddDevice<Touchscreen>();
        var left = new Vector2(Screen.width * .25f, Screen.height * .5f);
        var right = new Vector2(Screen.width * .7f, Screen.height * .55f);
        void Touch(int id, Vector2 point, UnityEngine.InputSystem.TouchPhase phase) =>
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = id, position = point, phase = phase });
        try
        {
            var feet = session.walker.transform.position;
            var forward = Camera.main.transform.forward;
            Touch(1, left, UnityEngine.InputSystem.TouchPhase.Began);
            Touch(2, right, UnityEngine.InputSystem.TouchPhase.Began);
            yield return null;
            Touch(1, left + Vector2.up * (Screen.height * .15f), UnityEngine.InputSystem.TouchPhase.Moved);
            Touch(2, right + Vector2.right * (Screen.width * .10f), UnityEngine.InputSystem.TouchPhase.Moved);
            yield return new WaitForSeconds(.25f);
            var travel = session.walker.transform.position - feet;
            Assert.That(new Vector2(travel.x, travel.z).magnitude, Is.GreaterThan(.2f));
            Assert.That(Vector3.Angle(Camera.main.transform.forward, forward), Is.GreaterThan(3));
            Touch(1, left, UnityEngine.InputSystem.TouchPhase.Ended);
            Touch(2, right, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return null;
        }
        finally { InputSystem.RemoveDevice(screen); }
    }

    [UnityTest]
    public IEnumerator FighterCollidesWithWorldAndNeedsHeadroomToStand()
    {
        yield return SceneManager.LoadSceneAsync("GreyboxMatch");
        var arena = Object.FindAnyObjectByType<GreyboxArena>();
        var motor = arena.GetComponentInChildren<FighterMotor>();
        var start = motor.transform.position;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = start + new Vector3(0, 1, 1.5f);
        wall.transform.localScale = new Vector3(2, 3, .2f);
        Physics.SyncTransforms();
        for (int i = 0; i < 90; ++i) motor.Step(Vector2.up, 0, true, false, 1f / 60);
        Assert.That(motor.Sprinting, Is.True);
        Assert.That(motor.transform.position.z - start.z, Is.InRange(0.1f, 1.2f));
        Assert.That(motor.transform.position.y, Is.InRange(-.05f, start.y + .1f));
        motor.Step(Vector2.up, 0, true, true, 1f / 60);
        Assert.That(motor.Sprinting, Is.False);
        motor.CycleStance();
        motor.CycleStance();
        Assert.That(motor.Stance, Is.EqualTo(2));
        wall.transform.position = motor.transform.position + Vector3.up * 1.2f;
        wall.transform.localScale = new Vector3(2, .2f, 2);
        Physics.SyncTransforms();
        motor.CycleStance();
        Assert.That(motor.Stance, Is.EqualTo(2));
        wall.SetActive(false);
        motor.CycleStance();
        Assert.That(motor.Stance, Is.Zero);
        Object.Destroy(wall);
    }

    [UnityTest]
    public IEnumerator PracticeOpensFromLobbyAndRespectsGroundRules()
    {
        string selection = PlayerPrefs.GetString("holywar.match.selection");
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        Submit(root.Q<Button>("edit-match"));
        yield return new WaitForSecondsRealtime(.2f);
        var next = root.Q<Button>("next-map");
        if (root.Q<Label>("map-name").text != MatchConfig.Practice.Map) Submit(next);
        Assert.That(root.Q<Label>("mode-name").text, Is.EqualTo(MatchConfig.Practice.Mode));
        Submit(root.Q<Button>("confirm"));
        yield return new WaitForSecondsRealtime(.2f);
        Submit(root.Q<Button>("launch"));
        for (int i=0; i<180 && SceneManager.GetActiveScene().name != "TestRange"; i++) yield return null;
        var session = Object.FindAnyObjectByType<PracticeSession>();
        Assert.That(session, Is.Not.Null);
        if (selection.Length == 0) PlayerPrefs.DeleteKey("holywar.match.selection");
        else PlayerPrefs.SetString("holywar.match.selection", selection);
        var ground = session.ground;
        var land = ground.GetComponent<Terrain>();
        var pit = new Vector3(-18, 0, -3);
        float original = land.SampleHeight(pit);
        ground.optionalDamage = false;
        Assert.That(ground.ApplyImpact(pit), Is.True);
        Assert.That(land.SampleHeight(pit), Is.LessThan(original - .5f));
        Assert.That(ground.ApplyImpact(Vector3.zero), Is.False);
        ground.optionalDamage = true;
        Assert.That(ground.ApplyImpact(Vector3.zero), Is.True);
        Assert.That(ground.ApplyImpact(new Vector3(-4,0,2)), Is.False);
        yield return new WaitForSeconds(.25f);
        Assert.That(session.walker.transform.position.y, Is.GreaterThanOrEqualTo(land.SampleHeight(session.walker.transform.position)));
        yield return SceneManager.LoadSceneAsync("TestRange");
        Assert.That(Object.FindAnyObjectByType<Terrain>().SampleHeight(pit), Is.EqualTo(original).Within(.01f));
    }
}
