using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using L = Kubrik.Legacy;

// Drifts a cloud along z (or x) and wraps it round, as the original CloudSplashScreen.js did on
// the splash, world select and World 1 map screens, and Cloud.js in the levels and other maps.
public class CloudDrift : MonoBehaviour {

    public float speed = 15f;
    [Tooltip("Drift along world z (across the world select row); otherwise along x.")]
    public bool alongZ = true;
    public float min = -400f;
    public float max = 1100f;

    // Sets a scene's original clouds moving; their old scripts only hold data now. The Cloud.js ones
    // drift past an area running from minZ to maxZ and wrap well outside it. scale is the scene's
    // size against the original's (levels 0.1, maps 1).
    public static void StartClouds(Scene scene, float minZ, float maxZ, float scale) {
        var background = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects()) {
            foreach (var cloud in root.GetComponentsInChildren<L.Cloud>(true)) {
                if (cloud.GetComponent<CloudDrift>() != null) continue;
                // Many were left turned 90 degrees in the scenes, edge on to the camera, and squashed.
                // The original squared them up as the level started.
                Transform t = cloud.transform;
                t.rotation = Quaternion.identity;
                Vector3 size = t.localScale;
                size.z = size.x;
                t.localScale = size;
                background.Add(t);

                // The further back a cloud is, the wider the view of it.
                float beyond = 120f * scale - 2f * t.position.x;
                var drift = cloud.gameObject.AddComponent<CloudDrift>();
                drift.speed = Random.Range(20f, 60f) * scale * (cloud.flipDirection ? -1f : 1f);
                drift.min = minZ - beyond;
                drift.max = maxZ + beyond;
            }
            foreach (var cloud in root.GetComponentsInChildren<L.CloudSplashScreen>(true)) {
                if (cloud.GetComponent<CloudDrift>() != null) continue;
                var drift = cloud.gameObject.AddComponent<CloudDrift>();
                drift.speed = cloud.cloudSpeed;
                drift.alongZ = cloud.wss;
                drift.min = cloud.min;
                drift.max = cloud.max;
            }
        }
        // The Cloud.js ones face x, and the cameras of the levels and maps look along -x.
        CloudLayers.Layer(background, Vector3.left, 10f * scale);
    }

    // Kept here, as reading it back each frame would add up rounding errors far from the origin.
    Vector3 place;

    void Start() {
        place = transform.position;
    }

    void Update() {
        if (alongZ) {
            place.z = Next(place.z);
        } else {
            place.x = Next(place.x);
        }
        transform.position = place;
    }

    float Next(float at) {
        if (speed >= 0f ? at >= max : at <= min) {
            return speed >= 0f ? min : max;
        }
        return at + speed * Time.deltaTime;
    }
}
