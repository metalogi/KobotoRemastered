using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LineAttachTrigger : LevelObjectBase {

    public LevelObjectLineAttach lineAttach;

    public bool onceOnly;
    public bool freezeOnExit;

    bool onceOnlyTriggered;

    protected override void DidEnterGameState (EGameState gameState, EGameState fromState){
        base.DidEnterGameState (gameState, fromState);
        if (gameState == EGameState.Play) {
            onceOnlyTriggered = false;
        }
    }

    protected override void OnKobotoEnter(Koboto koboto) {
        Debug.Log("Koboto enter");
        if (onceOnly) {
            if (onceOnlyTriggered) {
                return;
            }
            onceOnlyTriggered = true;
        }
        lineAttach.Freeze(false);
    } 

    // Only a trigger set to stop on exit freezes the platform again (TriggerSpline.stopOnExit); the
    // others start it and leave it running, so a platform that carries the creature out of the
    // trigger keeps going back and forth.
    protected override void OnKobotoExit(Koboto koboto) {
        if (freezeOnExit) {
            lineAttach.Freeze(true);
        }
    }
}
