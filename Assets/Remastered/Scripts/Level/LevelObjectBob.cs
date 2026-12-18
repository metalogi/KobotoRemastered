using UnityEngine;

// Moves up and down on a sine wave: port of the original SinY.js (y = start + amp * sin(time * freq)).
// Amplitude is in world units; the converter scales the original's. Moves a kinematic rigidbody
// through MovePosition, so creatures standing on it are carried.
public class LevelObjectBob : LevelObjectBase {

    public float amplitude = 1f;
    public float frequency = 1f;

    Vector3 startPosition;
    bool started;
    float time;
    Rigidbody rb;

    protected override void Init(EGameState gameState) {
        base.Init(gameState);
        rb = GetComponent<Rigidbody>();
    }

    protected override void DidRestartLevel() {
        base.DidRestartLevel();
        time = 0f;
        Place();
    }

    protected override void FixedUpdatePlay() {
        base.FixedUpdatePlay();
        time += Time.fixedDeltaTime;
        Place();
    }

    void Place() {
        if (!started) {
            startPosition = transform.position;
            started = true;
        }

        Vector3 p = startPosition + Vector3.up * amplitude * Mathf.Sin(time * frequency);
        if (rb != null && rb.isKinematic) rb.MovePosition(p);
        else transform.position = p;
    }
}
