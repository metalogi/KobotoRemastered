using UnityEngine;

// A camera point of interest (the original's Interest.js on the InterestZone prefab). When a creature
// comes into the zone's trigger, the game camera takes the zone's centre as its interest. With
// pullBackOnly (the default) it keeps aiming at the creatures and pulls back until the point is in
// frame; without, as the original, it aims part of the way towards the point (weight, the original's
// 0.5) and pulls back by the creatures' distance from it (GameCam).
// When the last creature leaves, the interest goes (if exit). GameCam.useInterestZones switches them
// all off.
//
// The zone checks each step whether a live creature's centre is inside its trigger, rather than
// counting trigger events: a creature swaps colliders as its state and tools change, and each swap
// reports an exit while it is still inside.
public class LevelObjectInterest : LevelObjectBase {

    [Tooltip("A creature coming into the zone makes it the camera's interest.")]
    public bool enter = true;
    [Tooltip("The last creature leaving the zone ends the interest.")]
    public bool exit = true;
    [Tooltip("The camera keeps aiming at the creatures and only pulls back until the zone's point is in frame. Off: as the original, the aim moves towards the point by weight.")]
    public bool pullBackOnly = true;
    [Range(0f, 1f)]
    [Tooltip("How far the camera's aim moves from the creatures towards the zone's centre (when not pull back only).")]
    public float weight = 0.5f;

    // The one the camera is using, if any.
    public static LevelObjectInterest Current { get; private set; }

    bool occupied;

    protected override void FixedUpdatePlay() {
        bool inside = AnyCreatureInside();
        if (inside && !occupied && enter) Current = this;
        else if (!inside && occupied && exit && Current == this) Current = null;
        occupied = inside;
    }

    bool AnyCreatureInside() {
        if (trigger == null || !trigger.enabled) return false;
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        if (level == null || level.kobotos == null) return false;
        foreach (Koboto k in level.kobotos) {
            if (k == null || k.currentState != KobotoState.Alive) continue;
            Vector3 p = k.transform.position;
            if ((trigger.ClosestPoint(p) - p).sqrMagnitude < 1e-6f) return true;
        }
        return false;
    }

    protected override void DidRestartLevel() {
        occupied = false;
        Clear();
    }

    public override void OnDisable() {
        base.OnDisable();
        occupied = false;
        Clear();
    }

    void Clear() {
        if (Current == this) Current = null;
    }
}
