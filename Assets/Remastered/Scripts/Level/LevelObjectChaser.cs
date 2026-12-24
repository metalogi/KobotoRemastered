using System.Collections.Generic;
using UnityEngine;

// The bad cloud that chases the creature: port of the original Chase.js (along a line) and Chase2.js
// (straight at the creature, through anything). It speeds up the further it is from the creature
// beyond catchUpDistance, so it is never left far behind. What it kills with is a Killzone below it.
// Along a line the original pushed it there with a spring, so it trails its place on the line by
// about half a second; the same spring is used here.
public class LevelObjectChaser : LevelObjectBase {

    [Tooltip("The line it follows. None: it flies straight at the creature.")]
    public KSpline line;
    [Tooltip("Metres per second.")]
    public float speed = 8f;
    [Tooltip("Speed added for each metre beyond the distance below.")]
    public float catchUp = 0.3f;
    [Tooltip("Metres from the creature beyond which it speeds up.")]
    public float catchUpDistance = 25f;
    [Tooltip("Stands still until a LevelObjectChaseTrigger starts it.")]
    public bool waitForTrigger;
    [Tooltip("Turns to point along its line.")]
    public bool turnAlongLine;
    [Tooltip("The part of it that sets off LevelObjectChaseSpeed zones. None: its centre.")]
    public Transform speedPoint;

    // The original's spring: forceStrength 50 over a 0.04 s step, and a drag of 1.
    const float Spring = 2f;
    const float Drag = 1f;
    // Seconds before it starts, as in the original.
    const float StartDelay = 0.5f;
    const float LookAhead = 0.05f;

    Rigidbody body;
    Vector3 homePosition;
    Quaternion homeRotation;
    readonly List<LevelObjectChaseSpeed> zones = new List<LevelObjectChaseSpeed>();
    readonly HashSet<LevelObjectChaseSpeed> inside = new HashSet<LevelObjectChaseSpeed>();

    float currentSpeed;
    float currentCatchUp;
    float t;
    float wait;
    bool chasing;
    Vector3 velocity;
    Vector3 position;

    // How far along its line it is (0 to 1).
    public float LineT { get { return t; } }
    public float CurrentSpeed { get { return currentSpeed; } }
    public bool Chasing { get { return chasing; } }

    protected override void Init(EGameState gameState) {
        base.Init(gameState);
        body = GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;
        homePosition = transform.position;
        homeRotation = transform.rotation;
        foreach (var zone in FindObjectsByType<LevelObjectChaseSpeed>(FindObjectsSortMode.None)) {
            if (zone.chaser == this) zones.Add(zone);
        }
    }

    // In place before the intro shows it.
    void Start() {
        GoHome();
    }

    protected override void DidRestartLevel() {
        base.DidRestartLevel();
        GoHome();
    }

    void GoHome() {
        t = 0f;
        velocity = Vector3.zero;
        currentSpeed = speed;
        currentCatchUp = catchUp;
        chasing = !waitForTrigger;
        wait = StartDelay;
        inside.Clear();
        position = line != null ? line.ReadPoint(0f) : homePosition;
        transform.SetPositionAndRotation(position, homeRotation);
        if (body != null) {
            body.position = position;
            body.rotation = homeRotation;
        }
    }

    // LevelObjectChaseTrigger calls this.
    public void StartChase(float delay) {
        if (chasing) return;
        chasing = true;
        wait = delay;
    }

    protected override void FixedUpdatePlay() {
        base.FixedUpdatePlay();
        if (!chasing) return;
        if (wait > 0f) {
            wait -= Time.fixedDeltaTime;
            return;
        }
        Koboto target = Target();
        if (target == null) return;

        CheckSpeedZones();
        float dt = Time.fixedDeltaTime;
        float distance = Vector3.Distance(target.transform.position, position);
        float now = currentSpeed + Mathf.Max(0f, distance - catchUpDistance) * currentCatchUp;

        if (line == null) {
            position = Vector3.MoveTowards(position, target.transform.position, now * dt);
        } else {
            t = Mathf.Clamp01(t + now * dt / Mathf.Max(0.01f, line.Length));
            Vector3 place = PlaceAt(t);
            velocity += ((place - position) * Spring - velocity * Drag) * dt;
            position += velocity * dt;
            if (turnAlongLine && t > 0f && t < 1f - LookAhead) {
                Vector3 ahead = PlaceAt(t + LookAhead) - place;
                if (ahead.sqrMagnitude > 0.0001f) {
                    Turn(Quaternion.Euler(-Mathf.Atan2(ahead.y, Mathf.Abs(ahead.z)) * Mathf.Rad2Deg, 0f, 0f));
                }
            }
        }
        if (body != null) body.MovePosition(position);
        else transform.position = position;
    }

    // The line eases in and out, as the original's did.
    Vector3 PlaceAt(float at) {
        return line.ReadPoint(KSpline.SmoothT(Mathf.Clamp01(at)));
    }

    void Turn(Quaternion rotation) {
        if (body != null) body.MoveRotation(rotation);
        else transform.rotation = rotation;
    }

    // Looked up each step rather than by trigger events: a zone the cloud starts in must count
    // again after a restart.
    void CheckSpeedZones() {
        Vector3 point = speedPoint != null ? speedPoint.position : position;
        foreach (var zone in zones) {
            if (zone == null) continue;
            if (!zone.Contains(point)) {
                inside.Remove(zone);
            } else if (inside.Add(zone)) {
                currentSpeed = zone.speed;
                currentCatchUp = zone.catchUp;
            }
        }
    }

    // The nearest creature that is still out.
    Koboto Target() {
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        if (level == null || level.kobotos == null) return null;
        Koboto nearest = null;
        float best = float.MaxValue;
        foreach (var koboto in level.kobotos) {
            if (koboto == null || koboto.currentState == KobotoState.Rescued || koboto.currentState == KobotoState.Dead) continue;
            float distance = (koboto.transform.position - position).sqrMagnitude;
            if (distance < best) {
                best = distance;
                nearest = koboto;
            }
        }
        return nearest;
    }
}
