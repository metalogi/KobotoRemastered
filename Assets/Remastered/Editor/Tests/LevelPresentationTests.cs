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
}
