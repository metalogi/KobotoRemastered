using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SimpleSplash : MonoBehaviour {

    // "-skip-splash" on the command line goes straight to the main scene (for automated checks).
    void Start() {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-skip-splash") >= 0) {
            SceneManager.LoadScene ("Main");
        }
    }

    public AudioSource music;

    const float musicFadeTime = 0.5f;
    bool leaving;

    // The Play button.
    public void LoadMain() {
        if (!leaving) StartCoroutine(FadeAndLoad());
    }

    IEnumerator FadeAndLoad() {
        leaving = true;
        yield return MusicPlayer.FadeOut(music, musicFadeTime);
        SceneManager.LoadScene ("Main");
    }
}
