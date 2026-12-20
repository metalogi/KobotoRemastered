using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

// Every level has what the hand-ported World 1 levels brought in: fireworks at each house for the
// win, and a directional light that casts shadows. Opens each level; nothing is saved.
public class LevelPresentationTests
{
    static int[] Levels() { return Enumerable.Range(1, 60).Where(n => System.IO.File.Exists(LevelConverter.Get(n).ScenePath)).ToArray(); }

    [Test]
    public void HasFireworksAndShadows([ValueSource(nameof(Levels))] int number)
    {
        EditorSceneManager.OpenScene(LevelConverter.Get(number).ScenePath);
        int houses = Object.FindObjectsByType<LevelObjectHome>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        var fireworks = Object.FindObjectsByType<LevelObjectFireworks>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Assert.That(fireworks.Length, Is.GreaterThanOrEqualTo(houses), "fireworks for each of " + houses + " houses");
        foreach (var f in fireworks) Assert.IsNotNull(f.fireworkVFXObj, f.name + " has no particles");
        var shadowLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(l => l.type == LightType.Directional && l.enabled && l.gameObject.activeInHierarchy && l.shadows != LightShadows.None).ToList();
        Assert.That(shadowLights.Count, Is.EqualTo(1), "one directional light casting shadows");
    }

    static int[] World2Levels() { return Levels().Where(n => LevelConverter.Get(n).world == 2).ToArray(); }

    // World 2 levels have the look tuned in level 22, and the converter's copy of it is current.
    [Test]
    public void World2HasTheTunedLook([ValueSource(nameof(World2Levels))] int number)
    {
        var scene = EditorSceneManager.OpenScene(LevelConverter.Get(number).ScenePath);
        var roots = scene.GetRootGameObjects().Select(g => g.transform).ToList();
        var look = LevelConverter.ReadLook(roots);
        var tuned = LevelConverter.World2Tuned;
        string what = "level " + number + " " + look + "\n  tuned " + tuned;
        Assert.That(Near(look.ambient, tuned.ambient), "ambient: " + what);
        Assert.That(Near(look.subtractiveShadow, tuned.subtractiveShadow), "subtractive shadow: " + what);
        Assert.That(Near(look.sun, tuned.sun), "sun colour: " + what);
        Assert.That(look.sunIntensity, Is.EqualTo(tuned.sunIntensity).Within(0.001f), "sun intensity: " + what);
        foreach (var fill in LevelConverter.Fills(roots))
            Assert.That(Near(fill.color, tuned.fill), fill.name + " fill colour: " + what);
    }

    static bool Near(Color a, Color b) { return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.003f; }
}
