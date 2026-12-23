using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Plays and frames the title screen: the original game's 3D splash (splash_3d), built into
// Scenes/Splash by SplashSetupTool. The company logo fades away to white, then the scene fades
// in as the camera pulls back from among the creatures while the game's logo drops in, and the Play button appears.
//
// The original was framed for 3:2 iPhone screens. Here everything it showed stays in view on any
// screen: a wider one sees more at the sides, a narrower one more above and below, and the sky, the
// ground and the clouds' paths grow to reach the edges.
//
// Browsers play no sound until the page has been tapped or a key pressed, so there the company logo
// waits for that, or the title tune would never be heard: the next tap is the Play button, which leaves.
// Not where the browser allows sound already.
public class SplashIntro : MonoBehaviour {

    const float DesignAspect = 3f / 2f;

    [Header("Scene")]
    public Camera cam;
    [Tooltip("The sky: a plane carried by the camera.")]
    public Transform backdrop;
    public Transform ground;
    public CloudDrift[] clouds;
    [Tooltip("The camera's move and the logo's drop.")]
    public Animation[] intro;
    [Tooltip("The title tune, from the company logo on.")]
    public AudioSource music;

    [Header("Overlay")]
    [Tooltip("The company logo with the white sheet behind it.")]
    public CanvasGroup companyScreen;
    public CanvasGroup companyLogo;
    public CanvasGroup playButton;

    [Header("Timing (seconds)")]
    public float logoFadeIn = 0.85f;
    public float logoHold = 0.9f;
    public float logoFadeOut = 0.7f;
    [Tooltip("The scene's fade in from white, once the company logo has gone.")]
    public float sceneFadeIn = 0.5f;
    [Tooltip("From the start of the camera's move to the Play button.")]
    public float playButtonWait = 2.5f;
    public float playButtonFadeIn = 0.8f;

    [Tooltip("Hold on the company logo until a tap or key, as in a browser that needs one for sound.")]
    public bool waitForTap;

    float designTan;
    float designFar;
    Vector3 backdropScale;
    Vector3 groundScale;
    float framedAspect;

    void Awake() {
        designTan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        designFar = cam.farClipPlane;
        backdropScale = backdrop.localScale;
        groundScale = ground.localScale;
        foreach (Animation a in intro) {
            a.clip.SampleAnimation(a.gameObject, 0f);
        }
        companyScreen.alpha = 1f;
        companyLogo.alpha = 0f;
        ShowPlayButton(0f);
        Frame();
    }

    IEnumerator Start() {
        SoundSettings.Apply();
        if (!waitForTap) StartCoroutine(PlayMusic());
        yield return Fade(logoFadeIn, t => companyLogo.alpha = t);
        bool startMusic = waitForTap;
        if (waitForTap || !SoundUnlocked) yield return WaitForTap();
        if (startMusic) StartCoroutine(PlayMusic());
        yield return new WaitForSeconds(logoHold);
        yield return Fade(logoFadeOut, t => companyLogo.alpha = 1f - t);
        foreach (Animation a in intro) {
            a.Play();
        }
        float introStart = Time.time;
        yield return Fade(sceneFadeIn, t => companyScreen.alpha = 1f - t);
        companyScreen.gameObject.SetActive(false);
        while (Time.time < introStart + playButtonWait) {
            yield return null;
        }
        yield return Fade(playButtonFadeIn, ShowPlayButton);
    }

    // From the beginning, once it can be heard. Played any sooner, a browser would skip the time in between.
    IEnumerator PlayMusic() {
        while (!SoundUnlocked) {
            yield return null;
        }
        music.Play();
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int KobotoSoundUnlocked(); // Plugins/WebGL/SoundUnlock.jslib

    static bool SoundUnlocked { get { return KobotoSoundUnlocked() != 0; } }
#else
    static bool SoundUnlocked { get { return true; } }
#endif

    // The end of a press: an iPhone does not count the start of one (nor should anyKeyDown, which does).
    IEnumerator WaitForTap() {
        Text prompt = MenuParts.AddText(companyScreen.transform, "Tap to start", 64, TextAnchor.MiddleCenter);
        prompt.color = MenuParts.PanelColor;
        MenuParts.Place(prompt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(600f, 100f));
        waitForTap = true;
        bool locked = !SoundUnlocked; // or until a press elsewhere, as on the page's fullscreen button
        while (waitForTap && !(locked && SoundUnlocked) && !Input.GetMouseButtonUp(0) && !(Input.anyKeyDown && !Input.GetMouseButtonDown(0))) {
            yield return null;
        }
        Destroy(prompt.gameObject);
    }

    static IEnumerator Fade(float seconds, System.Action<float> show) {
        for (float t = 0f; t < seconds; t += Time.deltaTime) {
            show(t / seconds);
            yield return null;
        }
        show(1f);
    }

    void ShowPlayButton(float alpha) {
        playButton.alpha = alpha;
        playButton.interactable = playButton.blocksRaycasts = alpha > 0.5f;
    }

    void LateUpdate() {
        if (!Mathf.Approximately(cam.aspect, framedAspect)) Frame();
    }

    // Fits the view to the screen's shape (again when a phone is turned or a window resized).
    void Frame() {
        framedAspect = cam.aspect;
        float wider = Mathf.Max(1f, framedAspect / DesignAspect);
        float taller = Mathf.Max(1f, DesignAspect / framedAspect);
        float tan = designTan * taller;
        cam.fieldOfView = 2f * Mathf.Atan(tan) * Mathf.Rad2Deg;

        // The sky is a Unity plane, which lies in its own x and z: across the view and up it. It leans
        // away from the camera, so a tall view needs some more of it, and sees it further off.
        float leaning = Mathf.Pow(taller, 0.2f);
        backdrop.localScale = Vector3.Scale(backdropScale, new Vector3(wider * leaning, 1f, taller * leaning));
        cam.farClipPlane = designFar * taller;
        // The original's ground only just reached the sides of a 3:2 screen.
        ground.localScale = Vector3.Scale(groundScale, new Vector3(1.4f * wider, 1f, 1f));

        // Clouds come round again once fully out of view.
        Transform eye = cam.transform;
        foreach (CloudDrift cloud in clouds) {
            float depth = Vector3.Dot(cloud.transform.position - eye.position, eye.forward);
            float reach = Mathf.Abs(depth) * tan * framedAspect + cloud.GetComponent<Renderer>().bounds.extents.x * 1.2f;
            cloud.min = eye.position.x - reach;
            cloud.max = eye.position.x + reach;
        }
    }
}
