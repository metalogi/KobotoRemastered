using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LevelObjectBreakableGroup : LevelObjectBase {

    LevelObjectBreakable[] breakables;
    AudioSource breakSound;
    bool broken;

    // Its pieces have been knocked loose.
    public bool IsBroken {
        get { return broken; }
    }

    public override void Awake()
    {
        base.Awake();
        breakables = GetComponentsInChildren<LevelObjectBreakable>();
        breakSound = GetComponent<AudioSource>();
    }

    protected override void DidRestartLevel()
    {
        base.DidRestartLevel();
        broken = false;
    }

    void OnTriggerEnter(Collider collider)
    {
        TryBreak(collider);
    }

    // The hammer can already be inside the trigger when it starts a swing.
    void OnTriggerStay(Collider collider)
    {
        TryBreak(collider);
    }

    void TryBreak(Collider collider)
    {
        IBreaker breaker = collider.GetComponentInParent<IBreaker>();
        if (breaker != null && breaker.IBreakerActive())
        {
            if (!broken && breakSound != null) breakSound.Play();
            broken = true;
            foreach (var breakable in breakables)
            {
                breakable.MakeBreakable(true);
            }
        }
    }
}
