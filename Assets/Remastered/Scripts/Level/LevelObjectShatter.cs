using UnityEngine;

// A floor or pane that the hammer smashes: port of the original ShatterBlast.js. When hit it cracks
// at once (the whole piece gives way to its fragments), and after a moment the fragments fall and it
// no longer holds anything up. Whole again when the level restarts.
public class LevelObjectShatter : LevelObjectBase {

    [Tooltip("The child shown while it is whole. The other children are its fragments.")]
    public GameObject whole;
    [Tooltip("Seconds from the hit to the fall.")]
    public float delay = 0.5f;

    Animation fall;
    AudioSource sound;
    bool broken;

    public bool IsBroken { get { return broken; } }

    protected override void Init(EGameState gameState) {
        base.Init(gameState);
        fall = GetComponent<Animation>();
        sound = GetComponent<AudioSource>();
        MakeWhole();
    }

    protected override void DidRestartLevel() {
        base.DidRestartLevel();
        MakeWhole();
    }

    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        SetFallSpeed(IsPaused() ? 0f : 1f);
    }

    void MakeWhole() {
        broken = false;
        if (fall != null && fall.clip != null) {
            // Fragments back to where they were before the fall.
            fall.Stop();
            fall.clip.SampleAnimation(gameObject, 0f);
        }
        Show(true);
        if (mainCollider != null) mainCollider.enabled = true;
    }

    // The hammer calls this.
    public void Break() {
        if (broken || !isActive) return;
        broken = true;
        Show(false);
        DoActionAfterUnpausedTime(Fall, delay);
    }

    void Fall() {
        if (fall != null && fall.clip != null) {
            fall[fall.clip.name].wrapMode = WrapMode.ClampForever;
            fall.Play();
        }
        if (sound != null) sound.Play();
        if (mainCollider != null) mainCollider.enabled = false;
    }

    void Show(bool isWhole) {
        if (whole == null) return;
        foreach (Transform child in transform) {
            var shown = child.GetComponent<Renderer>();
            if (shown != null) shown.enabled = (child.gameObject == whole) == isWhole;
        }
    }

    void SetFallSpeed(float speed) {
        if (fall == null) return;
        foreach (AnimationState state in fall) state.speed = speed;
    }
}
