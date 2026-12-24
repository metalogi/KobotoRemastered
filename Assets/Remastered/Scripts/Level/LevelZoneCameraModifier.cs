using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Moves the game camera. Two ways, which can be used together:
//   - camDistance pulls the camera back while the creature is in the zone;
//   - setsOffset, as the original's CameraOffsetZone: a creature coming in gives the camera an offset,
//     which it keeps after the creature leaves, until another such zone gives it a new one (zero to
//     put it back), another creature is chosen, or the level restarts (GameCam).
public class LevelZoneCameraModifier : LevelZone {

    [Tooltip("Pulls the camera back this far while the creature is in the zone.")]
    public float camDistance;

    [Tooltip("A creature coming into the zone moves the camera by the offset, and it stays so after the creature leaves, until another zone with this on changes it.")]
    public bool setsOffset;
    [Tooltip("How far the camera moves, in metres: x back from the level, y up, z along the level.")]
    public Vector3 offset;
    [Tooltip("How quickly the camera takes up the offset (the original's speed; 1 is most of the way in 2 seconds).")]
    public float speed = 1f;

    protected override void UpdateSensor(KobotoSensor kSense, Vector2 pointInZone)
    {
        kSense.cameraPushOut = camDistance;

    }
}
