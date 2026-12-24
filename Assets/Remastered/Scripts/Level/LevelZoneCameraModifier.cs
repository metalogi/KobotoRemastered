using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Moves the game camera. Two ways, which can be used together:
//   - camDistance pulls the camera back while the creature is in the zone;
//   - setsOffset moves the whole view by the offset while any live creature is in the zone. In the
//     original (CameraOffsetZone) the offset stayed when they left: staysAfterLeaving does that, until
//     a creature comes into another zone, another creature is chosen, or the level restarts (GameCam).
public class LevelZoneCameraModifier : LevelZone {

    [Tooltip("Pulls the camera back this far while the creature is in the zone.")]
    public float camDistance;

    [Tooltip("Moves the camera by the offset while a creature is in the zone.")]
    public bool setsOffset;
    [Tooltip("Keep the offset after the creatures leave, as the original game did, until one comes into another zone.")]
    public bool staysAfterLeaving;
    [Tooltip("How far the camera moves, in metres: x back from the level, y up, z along the level.")]
    public Vector3 offset;
    [Tooltip("How quickly the camera takes up the offset (the original's speed; 1 is most of the way in 2 seconds).")]
    public float speed = 1f;

    protected override void UpdateSensor(KobotoSensor kSense, Vector2 pointInZone)
    {
        kSense.cameraPushOut = camDistance;

    }
}
