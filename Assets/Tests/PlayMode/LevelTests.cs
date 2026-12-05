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
        Submit(root.Q<Button>("local-game"));
        yield return new WaitForSecondsRealtime(.2f);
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
        Vector3 OnGround(float x, float z)
        {
            var point = new Vector3(x, 0, z);
            point.y = land.SampleHeight(point) + land.transform.position.y + .08f;
            return point;
        }

        var pit = OnGround(-18, -3);
        float original = land.SampleHeight(pit);
        ground.optionalDamage = false;
        Assert.That(ground.ApplyGrenadeBlast(pit, .8f), Is.False);
        Assert.That(land.SampleHeight(pit), Is.EqualTo(original));
        Assert.That(ScorchAt(land, pit), Is.GreaterThan(.2f));
        Assert.That(ground.ApplyGrenadeBlast(pit, .1f), Is.True);
        float crater = land.SampleHeight(pit);
        Assert.That(original - crater, Is.InRange(.07f, .13f));
        Assert.That(ground.ApplyGrenadeBlast(pit, .1f), Is.False);
        Assert.That(land.SampleHeight(pit), Is.EqualTo(crater));
        Assert.That(ground.ApplyGrenadeBlast(OnGround(0, 0), .1f), Is.False);
        Assert.That(ScorchAt(land, Vector3.zero), Is.GreaterThan(.2f));
        ground.optionalDamage = true;
        Assert.That(ground.ApplyGrenadeBlast(OnGround(0, 0), .1f), Is.True);
        var road = OnGround(-4, 2);
        Assert.That(ground.ApplyGrenadeBlast(road, .1f), Is.False);
        Assert.That(ScorchAt(land, road), Is.GreaterThan(.2f));
        var water = OnGround(RangeGround.Channel(0), 0);
        Assert.That(ground.ApplyGrenadeBlast(water, .1f), Is.False);
        Assert.That(ScorchAt(land, water), Is.Zero);
        yield return new WaitForSeconds(.25f);
        Assert.That(session.walker.transform.position.y, Is.GreaterThanOrEqualTo(land.SampleHeight(session.walker.transform.position)));
        yield return SceneManager.LoadSceneAsync("TestRange");
        land = Object.FindAnyObjectByType<Terrain>();
        Assert.That(land.SampleHeight(pit), Is.EqualTo(original).Within(.01f));
        Assert.That(ScorchAt(land, pit), Is.Zero);
    }

    [UnityTest]
    public IEnumerator PracticeGrenadeFliesAndBouncesBeforeItMarksTheGround()
    {
        yield return SceneManager.LoadSceneAsync("TestRange");
        var session = Object.FindAnyObjectByType<PracticeSession>();
        var land = session.ground.GetComponent<Terrain>();
        var grenade = session.GetComponentInChildren<PracticeGrenade>();
        var root = session.GetComponent<UIDocument>().rootVisualElement;
        Vector3 aim = new(-9, 0, 12);
        aim.y = land.SampleHeight(aim) + land.transform.position.y;
        Vector3 explosion = default;
        bool detonated = false;
        grenade.Exploded += (position, _) => { explosion = position; detonated = true; };
        Submit(root.Q<Button>("tool"));
        Camera.main.transform.LookAt(aim);
        Submit(root.Q<Button>("fire"));
        Assert.That(grenade.Active, Is.True);
        Assert.That(detonated, Is.False);
        Assert.That(ScorchAt(land, aim), Is.Zero);
        var prop = GameObject.Find("Корпус гранаты").transform;
        Vector3 launch = prop.position;
        yield return new WaitForSeconds(.2f);
        Assert.That(grenade.Active, Is.True);
        Assert.That(Vector3.Distance(prop.position, launch), Is.GreaterThan(1f));

        float previousHeight = prop.position.y;
        float lowPoint = previousHeight;
        float rebound = 0f;
        bool descended = false;
        float deadline = Time.time + 2f;
        var fixedStep = new WaitForFixedUpdate();
        while (grenade.Active && Time.time < deadline)
        {
            yield return fixedStep;
            float height = prop.position.y;
            if (height < previousHeight)
            {
                if (!descended) lowPoint = previousHeight;
                descended = true;
                lowPoint = Mathf.Min(lowPoint, height);
            }
            if (descended) rebound = Mathf.Max(rebound, height - lowPoint);
            previousHeight = height;
        }

        Assert.That(grenade.Active, Is.False);
        Assert.That(detonated, Is.True);
        Assert.That(rebound, Is.InRange(.12f, .32f));
        Vector3 error = explosion - aim;
        Assert.That(new Vector2(error.x, error.z).magnitude, Is.LessThan(1.25f));
        Assert.That(ScorchAt(land, explosion), Is.GreaterThan(.2f));
    }

    static float ScorchAt(Terrain terrain, Vector3 point)
    {
        var data = terrain.terrainData;
        Vector3 local = point - terrain.transform.position;
        int x = Mathf.RoundToInt(local.x / data.size.x * (data.alphamapWidth - 1));
        int z = Mathf.RoundToInt(local.z / data.size.z * (data.alphamapHeight - 1));
        return data.GetAlphamaps(x, z, 1, 1)[0, 0, data.alphamapLayers - 1];
    }
}
