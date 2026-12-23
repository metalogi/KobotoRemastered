using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SimpleSplash : MonoBehaviour {

    // "-skip-splash" on the command line goes straight to the main scene (for automated checks).
    void Start() {
        CloudDrift.StartClouds(gameObject.scene, 0f, 0f, 1f);
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-skip-splash") >= 0) {
            LoadMain();
        }
    }

    public void LoadMain() {
        SceneManager.LoadScene ("Main");
    }
}
