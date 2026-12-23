using UnityEngine;

// Plays the object's looping sound while it moves, louder the faster it goes (the original's
// SplineFollow and platform.autoSound). Silent whenever the level stands still.
// The AudioSource's volume is the loudest it gets.
[RequireComponent(typeof(AudioSource))]
public class MovingSound : MonoBehaviour {

    [Tooltip("Speed at which it is at full volume, in m/s.")]
    public float fullSpeed = 3f;

    LoopSound sound;
    Vector3 last;
    float speed;

    void Start() {
        sound = LoopSound.On(GetComponent<AudioSource>());
        last = transform.position;
    }

    void FixedUpdate() {
        float now = (transform.position - last).magnitude / Time.fixedDeltaTime;
        last = transform.position;
        // A jump back to the start on a restart counts for no more than full speed.
        speed = Mathf.Lerp(speed, Mathf.Min(now, fullSpeed), 0.2f);
    }

    void Update() {
        if (speed > 0.05f) sound.Hold(Mathf.Sqrt(speed / fullSpeed));
    }
}
