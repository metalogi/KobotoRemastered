using UnityEngine;

// Makes stompers angry (faster, with shorter waits) when a creature comes into its trigger: port of the
// original Anger.js. They stay angry until the level restarts.
public class LevelObjectAngerZone : MonoBehaviour {

    public LevelObjectStomper[] stompers;

    void OnTriggerEnter(Collider other) {
        if (stompers == null || other.GetComponentInParent<Koboto>() == null) return;
        foreach (var s in stompers) {
            if (s != null) s.SetAngry(true);
        }
    }
}
