using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IntroCam : KCam {

    public LevelObjectLineAttach splineAttach;

    void Awake() {
        // The path's control points are cubes with box colliders, for picking them in the editor.
        // The end point sits near the creatures' spawn, and a creature that spawned touching it
        // was levered onto its side (it cannot be pushed out of the play plane), so the colliders
        // play no part in the game.
        if (splineAttach != null && splineAttach.line != null) {
            foreach (var c in splineAttach.line.GetComponentsInChildren<Collider>(true)) {
                c.enabled = false;
            }
        }
    }

    public void MoveToStart() {
        if (splineAttach != null && splineAttach.line != null) {
            splineAttach.MoveToStart();
        }
    }

    public bool IntroFinished() {
        if (splineAttach != null) {
            return splineAttach.t >= 0.99f;
        }
        return false;
    }
}
