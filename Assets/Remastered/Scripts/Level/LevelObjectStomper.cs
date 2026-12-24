using UnityEngine;

// A piston that stomps down and draws back up: port of the original Stomper.js.
// The shaft stretches along its local y (localScale.y = extension, 1 at rest), and the head rides on
// the shaft's end: head = shaft + (headPlacement - shaft at rest) * extension + head offset.
// Cycle: idle -> stomp (a small wind-up, then fast extension to stompRange) -> down (held) -> up (slow
// retraction to 1) -> idle. The kill zone under the head is live only while the stomp is coming down
// and for 0.2 s after it lands, as in the original.
// Rates are in extension units per second, so they need no scaling.
public class LevelObjectStomper : LevelObjectBase {

    public bool on = true;
    public float startDelay;
    public bool oneShot;

    public Transform shaft;
    public Transform head;
    public Transform headPlacement;

    [Tooltip("Wind-up: the shaft draws back by this fraction before stomping")]
    public float antip = 0.1f;
    public float antipTime = 0.1f;
    public float stompRange = 5.7f;
    public float stompOverShoot = 0.2f;
    public float stompSpeed = 50f;
    public float idleTime = 2f;
    public float downTime = 2.5f;
    public float upSpeed = 15f;

    [Header("While angry (LevelObjectAngerZone)")]
    public float angryStompSpeed = 50f;
    public float angryIdleTime = 2f;
    public float angryDownTime = 2.5f;
    public float angryUpSpeed = 15f;

    [Tooltip("Trigger colliders switched on while the stomp is coming down")]
    public Collider[] killColliders;

    public AudioSource upSound;
    public AudioSource downSound;
    public AudioSource stompSound;

    enum Phase { Waiting, Idle, Stomp, Down, Up, Done }

    Phase phase;
    float phaseTime;
    float extension = 1f;
    Vector3 baseLength;
    Vector3 headOffset;
    Rigidbody headBody;
    bool measured;
    bool angry;

    protected override void Init(EGameState gameState) {
        base.Init(gameState);
        Measure();
    }

    void Measure() {
        if (measured || shaft == null || head == null || headPlacement == null) return;
        // Taken at rest (extension 1), before anything moves.
        baseLength = headPlacement.position - shaft.position;
        headOffset = head.position - headPlacement.position;
        headBody = head.GetComponent<Rigidbody>();
        if (headBody != null) headBody.isKinematic = true;
        measured = true;
    }

    protected override void DidRestartLevel() {
        base.DidRestartLevel();
        Measure();
        extension = 1f;
        angry = false;
        SetKill(false);
        StopSounds();
        phase = on ? Phase.Waiting : Phase.Done;
        phaseTime = 0f;
        Place(true);
    }

    // Buttons call this in the original (one-shot stompers).
    public void Activate() {
        if (phase == Phase.Idle || phase == Phase.Waiting || phase == Phase.Done) Stomp();
    }

    // Until the level restarts, or it is calmed again.
    public void SetAngry(bool on) {
        angry = on;
    }

    public bool Angry { get { return angry; } }

    protected override void FixedUpdatePlay() {
        base.FixedUpdatePlay();
        if (!measured) return;
        float dt = Time.fixedDeltaTime;
        phaseTime += dt;

        switch (phase) {
        case Phase.Waiting:
            if (phaseTime >= startDelay) Enter(Phase.Idle);
            break;
        case Phase.Idle:
            if (phaseTime > (angry ? angryIdleTime : idleTime)) Stomp();
            break;
        case Phase.Stomp:
            if (extension > stompRange + stompOverShoot) {
                extension = stompRange;
                if (oneShot) {
                    if (stompSound != null) stompSound.Stop();
                    if (downSound != null) downSound.Play();
                    SetKill(false);
                    Enter(Phase.Done);
                } else {
                    Down();
                }
            } else if (phaseTime > antipTime) {
                SetKill(true);
                extension += (angry ? angryStompSpeed : stompSpeed) * dt;
            }
            break;
        case Phase.Down:
            if (phaseTime > 0.2f) SetKill(false);
            if (phaseTime > (angry ? angryDownTime : downTime)) Up();
            break;
        case Phase.Up:
            extension -= (angry ? angryUpSpeed : upSpeed) * dt;
            if (extension < 1f) {
                extension = 1f;
                Enter(Phase.Idle);
            }
            break;
        }
        Place(false);
    }

    void Enter(Phase p) {
        phase = p;
        phaseTime = 0f;
    }

    void Stomp() {
        if (upSound != null) upSound.Stop();
        if (stompSound != null) stompSound.Play();
        extension *= 1f - antip;
        Enter(Phase.Stomp);
    }

    void Down() {
        if (stompSound != null) stompSound.Stop();
        if (downSound != null) downSound.Play();
        Enter(Phase.Down);
    }

    void Up() {
        if (upSound != null) upSound.Play();
        SetKill(false);
        Enter(Phase.Up);
    }

    void Place(bool snap) {
        Vector3 s = shaft.localScale;
        s.y = extension;
        shaft.localScale = s;
        Vector3 p = shaft.position + baseLength * extension + headOffset;
        if (headBody != null && !snap) headBody.MovePosition(p);
        else head.position = p;
    }

    void SetKill(bool live) {
        if (killColliders == null) return;
        foreach (var c in killColliders) {
            if (c != null) c.enabled = live;
        }
    }

    void StopSounds() {
        if (upSound != null) upSound.Stop();
        if (downSound != null) downSound.Stop();
        if (stompSound != null) stompSound.Stop();
    }
}
