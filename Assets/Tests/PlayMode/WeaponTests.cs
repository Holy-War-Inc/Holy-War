using System;
using HolyWar.Gameplay;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class WeaponTests
{
    WeaponDefinition definition;

    [SetUp]
    public void CreateDefinition()
    {
        definition = ScriptableObject.CreateInstance<WeaponDefinition>();
        JsonUtility.FromJsonOverwrite("{\"id\":\"test-rifle\",\"displayName\":\"Test rifle\"}", definition);
    }

    [TearDown]
    public void DestroyDefinition() => Object.DestroyImmediate(definition);

    [Test]
    public void TwoInstancesShareOnlyTheDefinition()
    {
        var stats = definition.Stats;
        stats.MagazineCapacity = 2;
        stats.RoundsPerMinute = 120;
        stats.ReloadSeconds = 1;
        var first = new WeaponController(definition, stats);
        var second = new WeaponController(definition, stats);

        Assert.That(first.Definition, Is.SameAs(second.Definition));
        Assert.That(first.State, Is.Not.SameAs(second.State));
        Assert.That(first.TryConsumeRound(0), Is.True);
        Assert.That(first.TryConsumeRound(.49), Is.False);
        Assert.That(first.TryConsumeRound(.5), Is.True);
        Assert.That(first.TryConsumeRound(1), Is.False);
        Assert.That(first.State.RoundsInMagazine, Is.Zero);
        Assert.That(second.State.RoundsInMagazine, Is.EqualTo(2));

        Assert.That(first.TryStartReload(1), Is.True);
        Assert.That(first.TryStartReload(1.25), Is.False);
        Assert.That(first.TryConsumeRound(1.5), Is.False);
        Assert.That(first.TryCompleteReload(1.99, 1), Is.Zero);
        Assert.That(first.State.IsReloading, Is.True);
        Assert.That(second.State.IsReloading, Is.False);
        Assert.That(first.TryCompleteReload(2, 1), Is.EqualTo(1));
        Assert.That(first.TryCompleteReload(2, 1), Is.Zero);
        Assert.That(first.State.RoundsInMagazine, Is.EqualTo(1));
        Assert.That(second.State.RoundsInMagazine, Is.EqualTo(2));
    }

    [Test]
    public void EffectiveStatsBelongToOneInstance()
    {
        var original = definition.Stats;
        var modified = original;
        modified.MagazineCapacity += 5;
        modified.SpreadDegrees = 0;
        var equipped = new WeaponController(definition, modified);
        modified.MagazineCapacity = 1;

        Assert.That(equipped.State.RoundsInMagazine, Is.EqualTo(original.MagazineCapacity + 5));
        Assert.That(equipped.Stats.SpreadDegrees, Is.Zero);
        Assert.That(new WeaponController(definition).State.RoundsInMagazine, Is.EqualTo(original.MagazineCapacity));
        Assert.That(definition.Stats, Is.EqualTo(original));
    }

    [Test]
    public void InvalidRuntimeStatsAreRejected()
    {
        var stats = definition.Stats;
        stats.ProjectileSpeed = float.NaN;
        Assert.Throws<ArgumentOutOfRangeException>(() => new WeaponController(definition, stats));
        var invalidDefinition = ScriptableObject.CreateInstance<WeaponDefinition>();
        try
        {
            Assert.Throws<ArgumentException>(() => new WeaponController(invalidDefinition));
        }
        finally
        {
            Object.DestroyImmediate(invalidDefinition);
        }
    }

    [TestCase(HitZone.Head, 3f)]
    [TestCase(HitZone.Torso, 1f)]
    [TestCase(HitZone.Arm, .7f)]
    [TestCase(HitZone.Leg, .7f)]
    public void ZoneMultiplierUsesTheSharedBaseline(HitZone zone, float multiplier)
    {
        Assert.That(WeaponDefinition.GetHitZoneMultiplier(zone), Is.EqualTo(multiplier));
    }

#if UNITY_EDITOR
    [Test]
    public void InspectorCorrectsInvalidSerializedValues()
    {
        var serialized = new SerializedObject(definition);
        serialized.FindProperty("id").stringValue = "  validated-rifle  ";
        var stats = serialized.FindProperty("stats");
        stats.FindPropertyRelative(nameof(WeaponStats.MagazineCapacity)).intValue = -5;
        stats.FindPropertyRelative(nameof(WeaponStats.RoundsPerMinute)).floatValue = 0f;
        stats.FindPropertyRelative(nameof(WeaponStats.SpreadDegrees)).floatValue = 181f;
        stats.FindPropertyRelative(nameof(WeaponStats.ReloadSeconds)).floatValue = -1f;
        serialized.ApplyModifiedProperties();

        Assert.That(definition.Id, Is.EqualTo("validated-rifle"));
        Assert.That(definition.Stats.MagazineCapacity, Is.EqualTo(1));
        Assert.That(definition.Stats.RoundsPerMinute, Is.Positive);
        Assert.That(definition.Stats.SpreadDegrees, Is.EqualTo(180f));
        Assert.That(definition.Stats.ReloadSeconds, Is.Zero);
        Assert.That(new WeaponController(definition).State.RoundsInMagazine, Is.EqualTo(1));
    }
#endif
}
