using UnityEngine;

// Turns about its vertical axis to face the selected creature (or the first one): port of the
// original LookAtPlayer.js, used by the background penguins (W2Poyo1) in World 2 level 1.
// Like the original it aims at a point level with itself and some way towards the camera
// (+x; the original's 60 units, 6 m here), so it half-faces the viewer as it watches.
public class LookAtCreature : MonoBehaviour {

    [Tooltip("How far towards the camera (+x) from the creature to aim, in world units.")]
    public float towardsCamera = 6f;

    void Update() {
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        if (level == null) return;
        Koboto target = level.GetSelectedKoboto();
        if (target == null && level.kobotos != null && level.kobotos.Count > 0) target = level.kobotos[0];
        if (target == null) return;

        Vector3 aim = target.transform.position;
        aim.y = transform.position.y;
        aim.x += towardsCamera;
        transform.LookAt(aim);
    }
}
