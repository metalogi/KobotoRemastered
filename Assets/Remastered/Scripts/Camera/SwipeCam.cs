using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SwipeCam : KCam {

    public Vector3 targetOffset;

    // Made with the camera, not in Start: WorldMap.Start adds the houses, and the order the two
    // Starts run in differs between maps (World 3's ran WorldMap's first and hit a null list).
    readonly List<Vector3> targetPoints = new List<Vector3>();
    int currentTargetIndex;

    public void AddTarget(Vector3 targetPos) {
        targetPoints.Add(targetPos);
    }

    public void JumpToTarget(int targetIndex) {
        currentTargetIndex = targetIndex;
        transform.position = targetPoints[targetIndex] + targetOffset;
    }

    void Update() {
        transform.position = targetPoints[currentTargetIndex] + targetOffset;
    }




}
