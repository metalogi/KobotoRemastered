using UnityEngine;

// Starts a chaser that is waiting (LevelObjectChaser.waitForTrigger) when a creature comes in: the
// original's TriggerSpline on a chaser.
public class LevelObjectChaseTrigger : LevelObjectBase {

    public LevelObjectChaser chaser;
    [Tooltip("Seconds from the creature coming in to the chase starting.")]
    public float delay;

    protected override void OnKobotoEnter(Koboto koboto) {
        if (chaser != null) chaser.StartChase(delay);
    }
}
