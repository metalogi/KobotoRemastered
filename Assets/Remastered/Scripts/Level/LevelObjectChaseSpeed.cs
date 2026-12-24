using UnityEngine;

// Changes a chaser's speed when it comes in here, until the next zone or a restart: port of the
// original SetChaseSpeed.js. The chaser does the looking (LevelObjectChaser.CheckSpeedZones).
public class LevelObjectChaseSpeed : MonoBehaviour {

    public LevelObjectChaser chaser;
    [Tooltip("Metres per second.")]
    public float speed = 8f;
    [Tooltip("Speed added for each metre beyond the chaser's catch-up distance.")]
    public float catchUp = 0.3f;

    Collider area;

    public bool Contains(Vector3 point) {
        if (area == null) area = GetComponent<Collider>();
        return area != null && area.enabled && (area.ClosestPoint(point) - point).sqrMagnitude < 0.0001f;
    }
}
