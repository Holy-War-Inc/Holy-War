using System.Collections;
using HolyWar.Gameplay;
using HolyWar.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class LevelTests
{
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
    public IEnumerator PracticeOpensFromLobbyAndRespectsGroundRules()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        using (var e = NavigationSubmitEvent.GetPooled())
        {
            e.target = root.Q<Button>("range");
            root.Q<Button>("range").SendEvent(e);
        }
        for (int i=0; i<180 && SceneManager.GetActiveScene().name != "TestRange"; i++) yield return null;
        var session = Object.FindAnyObjectByType<PracticeSession>();
        Assert.That(session, Is.Not.Null);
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
