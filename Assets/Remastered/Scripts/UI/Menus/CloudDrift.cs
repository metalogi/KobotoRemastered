using UnityEngine;

// Drifts a cloud along z (or x) and wraps it round, as the original CloudSplashScreen.js did on
// the world select screen.
public class CloudDrift : MonoBehaviour {

    public float speed = 15f;
    [Tooltip("Drift along world z (across the world select row); otherwise along x.")]
    public bool alongZ = true;
    public float min = -400f;
    public float max = 1100f;

    void Update() {
        Vector3 p = transform.position;
        if (alongZ) {
            p.z = p.z < max ? p.z + speed * Time.deltaTime : min;
        } else {
            p.x = p.x < max ? p.x + speed * Time.deltaTime : min;
        }
        transform.position = p;
    }
}
