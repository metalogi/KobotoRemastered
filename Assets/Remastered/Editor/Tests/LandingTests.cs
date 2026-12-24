using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// A creature on wheels that lands while a direction is held must land on all its wheels and keep
// rolling: it used to land tilted by the input and stay propped on two wheels, losing its speed.
//
//   Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode
//             -testFilter LandingTests -testResults <results.xml> -logFile <log>
public class LandingTests
{
    const string MainScene = "Assets/Remastered/Scenes/Main.unity";
    const float Timeout = 30f;
    // Further than this from the surface's normal while touching it is a tilted landing.
    const float MaxTilt = 12f;
    const float MaxTiltedSeconds = 0.2f;

    struct Case
    {
        public string name;
        public float slope, tilt, rise, forward, gap, input;
        public bool ceiling;
    }

    static Case Floor(string name, float slope, float tilt, float height, float forward, float input)
    {
        return new Case { name = name, slope = slope, tilt = tilt, gap = height, forward = forward, input = input };
    }

    static Case Ceiling(string name, float slope, float tilt, float gap, float rise, float forward, float input)
    {
        return new Case { name = name, slope = slope, tilt = tilt, gap = gap, rise = rise, forward = forward, input = input, ceiling = true };
    }

    // World 1 level 1 with the wheels on, holding right from the start over its bumps.
    [UnityTest]
    public IEnumerator WheelsKeepRollingOverTheBumps()
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartPlay(() => AppController.Instance.PlayLevel(1, 1));
        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        yield return Wait(1f);
        k.AddAttachment(EAttachmentType.Wheels);
        yield return Wait(0.5f);
        var path = new StringBuilder();
        InputManager.Instance.simulatedMove = 1f;
        float tilted = 0f, longest = 0f, last = Time.fixedTime, end = last + 8f;
        while (Time.fixedTime < end && k.currentState == KobotoState.Alive)
        {
            yield return null;
            float now = Time.fixedTime, dt = now - last;
            if (dt <= 0f) continue;
            last = now;
            bool touching = (bool)Private(k, "touchingGround");
            Vector3 normal = (Vector3)Private(k, "touchingGroundNormal");
            var s = (KobotoSensor)Private(k, "sensors");
            float off = touching ? Vector3.Angle(k.transform.up, normal) : 0f;
            tilted = touching && off > MaxTilt && !s.onGround ? tilted + dt : 0f;
            longest = Mathf.Max(longest, tilted);
            path.AppendFormat("  t={0:0.00} z={1:0.00} y={2:0.00} v=({3:0.0},{4:0.0}) tilt={5:0} touching={6} off={7:0} onGround={8} air={9:0.00} dist={10:0.00}\n",
                now, k.transform.position.z, k.transform.position.y, k.Body.linearVelocity.z, k.Body.linearVelocity.y,
                Tilt(k), touching, off, s.onGround, s.inAirTime, s.closeToGround ? s.distanceToGround : -1f);
        }
        InputManager.Instance.simulatedMove = 0f;
        Debug.Log("LandingTests World 1 level 1: longest propped on two wheels " + longest.ToString("0.00") + " s, reached z " + k.transform.position.z.ToString("0.0") + "\n" + path);
        Assert.Less(longest, MaxTiltedSeconds, "stayed propped on two wheels");
        yield return new ExitPlayMode();
    }

    // Launched at flat and sloping floors, and for the double wheels ceilings, already tilted.
    [UnityTest]
    public IEnumerator LandsOnAllWheels([Values(EAttachmentType.Wheels, EAttachmentType.DoubleWheels)] EAttachmentType tool)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartPlay(() => AppController.Instance.PlayToolTestLevel());
        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        yield return Wait(1f);
        k.AddAttachment(tool);
        Vector3 origin = k.transform.position + new Vector3(0f, 20f, 60f);

        var cases = new List<Case> {
            Floor("flat floor, short hop", 0f, 40f, 0.8f, 10f, 1f),
            Floor("flat floor, 3 m drop", 0f, 40f, 3f, 10f, 1f),
            Floor("flat floor, 3 m drop, left", 0f, -40f, 3f, -10f, -1f),
            Floor("flat floor, 8 m drop", 0f, 40f, 8f, 10f, 1f),
            Floor("downhill, 3 m drop", 20f, 40f, 3f, 10f, 1f),
            Floor("uphill, 3 m drop", -20f, 40f, 3f, 10f, 1f),
            Floor("uphill, short hop", -20f, 40f, 0.8f, 10f, 1f),
        };
        if (tool == EAttachmentType.DoubleWheels)
        {
            cases.Add(Ceiling("ceiling, close", 0f, 40f, 1f, 10f, 10f, 1f));
            cases.Add(Ceiling("ceiling, close, tilted back", 0f, -40f, 1f, 10f, 10f, 1f));
            cases.Add(Ceiling("ceiling, fast", 0f, -40f, 3f, 18f, 10f, 1f));
            cases.Add(Ceiling("ceiling, left", 0f, 40f, 3f, 14f, -10f, -1f));
            cases.Add(Ceiling("ceiling sloping up", -20f, 30f, 2f, 14f, 10f, 1f));
            cases.Add(Ceiling("ceiling sloping down", 20f, -40f, 2f, 14f, 10f, 1f));
        }

        var report = new StringBuilder();
        var failures = new List<string>();
        foreach (Case c in cases)
        {
            // The surface passes through the origin, turned about the creature's sideways axis.
            Quaternion turn = Quaternion.Euler(c.slope, 0f, 0f);
            Vector3 normal = turn * (c.ceiling ? Vector3.down : Vector3.up);
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.transform.localScale = new Vector3(6f, 1f, 50f);
            slab.transform.SetPositionAndRotation(origin - 0.5f * normal, turn);

            // Tilted, with the gap between its nearest point and the surface.
            Quaternion lean = Quaternion.AngleAxis(c.tilt, Vector3.right);
            k.transform.SetPositionAndRotation(origin, lean);
            Physics.SyncTransforms();
            Vector3 position = origin + (c.gap - Gap(k, origin, normal)) * normal;
            k.Body.position = position;
            k.Body.rotation = lean;
            k.transform.SetPositionAndRotation(position, lean);
            k.Body.linearVelocity = new Vector3(0f, c.rise, c.forward);
            k.Body.angularVelocity = Vector3.zero;
            InputManager.Instance.simulatedMove = c.input;

            var path = new StringBuilder();
            float started = Time.fixedTime, last = started, touchedAt = -1f, tiltedFor = 0f, impactTilt = 0f, speedBefore = 0f, slowest = float.MaxValue;
            while (Time.fixedTime < started + 4f && (touchedAt < 0f || Time.fixedTime < touchedAt + 0.5f))
            {
                yield return null;
                float now = Time.fixedTime, dt = now - last;
                if (dt <= 0f) continue;
                last = now;
                float gap = Gap(k, origin, normal);
                float off = Vector3.Angle(k.transform.up, c.ceiling ? -normal : normal);
                float speed = Mathf.Sign(c.input) * Vector3.Dot(k.Body.linearVelocity, turn * Vector3.forward);
                if (touchedAt < 0f && gap < 0.06f) { touchedAt = now; impactTilt = off; }
                if (touchedAt < 0f) speedBefore = speed;
                else
                {
                    if (gap < 0.3f && off > MaxTilt) tiltedFor += dt;
                    slowest = Mathf.Min(slowest, speed);
                }
                var s = (KobotoSensor)Private(k, "sensors");
                path.AppendFormat("    t={0:0.00} gap={1:0.00} off={2:0} speed={3:0.0} ground={4} ceiling={5}\n", now - started, gap, off, speed, s.onGround, s.onCeiling);
            }
            InputManager.Instance.simulatedMove = 0f;
            string line = string.Format("  {0}, {1}: touched after {2:0.00} s tilted {3:0} deg, then {4:0.00} s tilted; speed {5:0.0}, slowest after {6:0.0}",
                tool, c.name, touchedAt - started, impactTilt, tiltedFor, speedBefore, slowest);
            report.AppendLine(line);
            Debug.Log("LandingCase" + line + "\n" + path);
            if (touchedAt < 0f || tiltedFor > MaxTiltedSeconds || k.currentState != KobotoState.Alive) failures.Add(line);
            Object.Destroy(slab);
            yield return null;
            if (k.currentState != KobotoState.Alive) break;
        }
        Debug.Log("LandingTests " + tool + ":\n" + report);
        Assert.IsEmpty(failures, "stayed tilted on the surface:\n" + string.Join("\n", failures));
        yield return new ExitPlayMode();
    }

    // The wheels' landing correction is not for the spring: worn together, the spring keeps its tilt.
    [UnityTest]
    public IEnumerator SpringIsNotTurnedToTheLanding([Values(EAttachmentType.Wheels, EAttachmentType.DoubleWheels)] EAttachmentType wheels)
    {
        EditorSceneManager.OpenScene(MainScene);
        yield return new EnterPlayMode();
        yield return StartPlay(() => AppController.Instance.PlayToolTestLevel());
        Koboto k = GameManager.Instance.currentLevel.kobotos[0];
        yield return Wait(1f);
        k.AddAttachment(wheels);
        Vector3 origin = k.transform.position + new Vector3(0f, 20f, 60f);
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.transform.localScale = new Vector3(6f, 1f, 50f);
        slab.transform.position = origin - 0.5f * Vector3.up;

        // The same drop without the spring (corrected, so the check can see it) and then with it.
        var corrected = new int[2];
        for (int spring = 0; spring < 2; spring++)
        {
            if (spring == 1) k.AddAttachment(EAttachmentType.Spring);
            Assert.IsTrue(k.HasTool(wheels), "wheels still on");
            Quaternion lean = Quaternion.AngleAxis(40f, Vector3.right);
            Vector3 position = origin + 5f * Vector3.up;
            k.Body.position = position;
            k.Body.rotation = lean;
            k.transform.SetPositionAndRotation(position, lean);
            k.Body.linearVelocity = new Vector3(0f, 0f, 5f);
            k.Body.angularVelocity = Vector3.zero;
            InputManager.Instance.simulatedMove = 1f;
            float end = Time.fixedTime + 2f;
            while (Time.fixedTime < end)
            {
                yield return null;
                if (((KobotoMoveForce)Private(k, "moveForce")).tiltResponse > 4.5f) corrected[spring]++;
            }
            InputManager.Instance.simulatedMove = 0f;
        }
        Debug.Log("LandingTests " + wheels + ": corrected frames without spring " + corrected[0] + ", with spring " + corrected[1]);
        Assert.Greater(corrected[0], 0, "wheels alone should be turned to the landing");
        Assert.AreEqual(0, corrected[1], "the spring was turned to the landing");
        yield return new ExitPlayMode();
    }

    // Distance from the creature's collider to the surface.
    static float Gap(Koboto k, Vector3 point, Vector3 normal)
    {
        var collider = (Collider)Private(k, "activeCollider");
        Transform t = k.transform;
        float nearest = float.MaxValue;
        var capsule = collider as CapsuleCollider;
        if (capsule != null)
        {
            float half = Mathf.Max(0f, capsule.height / 2f - capsule.radius);
            for (int i = -1; i <= 1; i += 2)
                nearest = Mathf.Min(nearest, Vector3.Dot(t.TransformPoint(capsule.center + i * half * Vector3.up) - point, normal) - capsule.radius * t.lossyScale.y);
            return nearest;
        }
        var box = (BoxCollider)collider;
        for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                nearest = Mathf.Min(nearest, Vector3.Dot(t.TransformPoint(box.center + 0.5f * new Vector3(0f, y * box.size.y, z * box.size.z)) - point, normal));
        return nearest;
    }

    static object Private(Koboto k, string field)
    {
        return typeof(Koboto).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(k);
    }

    static float Tilt(Koboto k)
    {
        return Vector3.SignedAngle(Vector3.up, k.transform.up, Vector3.right);
    }

    static IEnumerator StartPlay(System.Action play)
    {
        double start = EditorApplication.timeSinceStartup;
        while (AppController.Instance == null || ProgressManager.instance == null)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "AppController did not start");
            yield return null;
        }
        yield return Wait(2f);
        play();
        start = EditorApplication.timeSinceStartup;
        while (GameManager.Instance == null || GameManager.Instance.currentLevel == null
               || GameManager.Instance.currentState != EGameState.Play
               || GameManager.Instance.currentLevel.kobotos == null
               || GameManager.Instance.currentLevel.kobotos.Count < 1)
        {
            Assert.Less(EditorApplication.timeSinceStartup - start, Timeout, "level did not reach Play");
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end)
            yield return null;
    }
}
