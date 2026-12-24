using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LevelObjectLineAttach : LevelObjectBase {

    public float t;
    public float moveTime = 1f;
    public float pauseTime = 1f;
    public bool pingPong;
    public bool cycle;
    public bool smooth = true;
    public AbstractLine line;
    public MovePhase startState;
    public bool startFrozen;
 

    float startT;
    Rigidbody rb;
    float dT;

    public enum MovePhase {
        MoveUp,
        PauseTop,
        MoveDown,
        PauseBottom
    }

    MovePhase phase;
   
    float phaseTime;

    bool frozen;


    protected override void Init (EGameState gameState) {
        base.Init (gameState);
  
        startT = t;
        rb = GetComponent<Rigidbody>();
        if (rb != null) {
            rb.isKinematic = true;
        }
        phase = startState;
        frozen = startFrozen;




    }

    // Puts it at the start of its line now, rather than at the first physics step it moves in.
    public void MoveToStart() {
        t = startT;
        transform.position = line.ReadPoint(smooth ? KSpline.SmoothT(t) : t);
    }

    public void Freeze(bool freeze) {
        frozen = freeze;

            
    }

    protected override void WillExitGameState(EGameState gameState, EGameState toState) {
        base.WillExitGameState (gameState, toState);

    }

    protected override void DidEnterGameState (EGameState gameState, EGameState fromState) {
        bool wasActive = isActive;
        base.DidEnterGameState (gameState, fromState);
        if (isActive) {
            // Back from the map view or pause, carry on from where the platform was; otherwise
            // (a new start or a restart) go back to the start of the line.
            if (!GameManager.IsResumeFrom(fromState)) {
                t = startT;
                phaseTime = 0f;
                phase = startState;
                frozen = startFrozen;
                dT = 0f;
            }

        }
    }

    protected override void FixedUpdatePlay() {
        base.FixedUpdatePlay();

         



        if (!frozen) {

          
            switch(phase) {
            case MovePhase.MoveUp:
                
                dT = Mathf.Lerp(dT, Time.fixedDeltaTime / moveTime, 0.25f);
              

                if (t >= 1f) {
                    phase = MovePhase.PauseTop;
                    phaseTime = 0f;
                }
                break;
            case MovePhase.PauseTop:
                phaseTime += Time.fixedDeltaTime;
                dT = 0f;
                if (phaseTime >= pauseTime) {
                    phase = cycle? MovePhase.MoveUp : MovePhase.MoveDown;
                    if (cycle) {
                        t = 0f;
                    }
                    phaseTime = 0f;
                }
                break;
            case MovePhase.MoveDown:
                dT = Mathf.Lerp(dT, -Time.fixedDeltaTime / moveTime, 0.25f);
              
        
                if (t <= 0f) {
                    phase = MovePhase.PauseBottom;
                    phaseTime = 0f;
                }
                break;
            case MovePhase.PauseBottom:
                phaseTime += Time.fixedDeltaTime;
                dT = 0;
                if (phaseTime >= pauseTime) {
                    phase = MovePhase.MoveUp;
                    phaseTime = 0f;
                }
                break;
            }
          
        } else {

            dT *= 0.98f;
        }

        t += dT;

        float outT = t;
        if (smooth) {
            outT = KSpline.SmoothT(t);
        }

        Vector3 newPos = line.ReadPoint(outT);

        if (rb != null) {
            rb.MovePosition (newPos);
        } else {
            transform.position = newPos;
        }

    }
}
