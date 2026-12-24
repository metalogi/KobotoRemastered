using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The world select screen, ported from the original WorldSelectScreen.js and WorldLoader.js
// (scene 3-Ed/worldSelectScreen). The camera slides along a row of worlds; each world has its own
// light, which is off while the world is locked. Left/right (arrows, A/D, the on-screen arrows)
// move between worlds; Enter, Space or clicking the world in view opens its map. A world that has
// just been unlocked by finishing the previous one lights up and loses its "LOCKED" sign.
// Lives on the scene's camera; Koboto > World Select > Set Up World Select Scene fills it in.
// The original's fourth stop, the trophy room, was never finished and is left out.
public class WorldSelect : MonoBehaviour {

    [System.Serializable]
    public class WorldSlot {
        public int worldNumber;
        [Tooltip("The world's model and click collider; the camera centres on its z.")]
        public Transform placement;
        [Tooltip("Plays the world's bounce when it is chosen.")]
        public Animation anim;
        public Light worldLight;
        [Tooltip("Extra light for the snow globe (World 2), kept at four times the world light.")]
        public Light snowLight;
        [Tooltip("World light intensity when unlocked.")]
        public float litIntensity = 0.9f;
        [Tooltip("The \"LOCKED\" sign, hidden once the world is unlocked.")]
        public Renderer lockSign;
        [Tooltip("The snow inside the globe (World 2).")]
        public SnowGlobe snow;
        [System.NonSerialized] public bool unlocked;
    }

    public WorldSlot[] worlds;

    [Tooltip("How quickly the camera catches up with the chosen world (original 7).")]
    public float snapSpeed = 7f;
    [Tooltip("Seconds for a newly unlocked world's light to come up (original 4).")]
    public float unlockTime = 4f;
    [Tooltip("Seconds of the bounce before the map loads (original 1.1).")]
    public float chooseDelay = 1.1f;
    [Tooltip("How hard choosing World 2 shakes its snow globe, and for how long (original 15, 0.5).")]
    public float shakeStrength = 15f;
    public float shakeTime = 0.5f;
    [Tooltip("Music fade-out before the map loads (original 0.5).")]
    public float musicFadeTime = 0.5f;

    public AudioSource arrowSound;
    public AudioSource chooseSound;
    public AudioSource music;

    int index;
    bool choosing;
    bool pressed; // the mouse or finger went down on this screen
    float cameraX, cameraY;
    Camera cam;
    RectTransform hud;
    Button leftArrow, rightArrow;
    Text title, hint;

    void Start() {
        cam = GetComponent<Camera>();
        cameraX = transform.position.x;
        cameraY = transform.position.y;

        var progress = ProgressManager.instance;
        int pending = progress != null ? progress.TakePendingWorldUnlock() : 0;
        foreach (var w in worlds) {
            w.unlocked = progress == null ? w.worldNumber == 1 : progress.IsWorldUnlocked(w.worldNumber);
            bool showLit = w.unlocked && w.worldNumber != pending;
            SetLight(w, showLit ? w.litIntensity : 0f);
            if (w.lockSign != null) w.lockSign.enabled = !showLit;
            if (w.snow != null && showLit) w.snow.Begin();
        }

        index = SlotOf(pending > 0 ? pending : ProgressManager.CurrentWorldNumber);
        if (pending > 0 && index > 0) {
            // Start on the world just finished, then move on and open the next one.
            SnapTo(index - 1);
            StartCoroutine(Unlock(index));
        } else {
            SnapTo(index);
        }
        BuildHud();
    }

    int SlotOf(int worldNumber) {
        for (int i = 0; i < worlds.Length; i++) {
            if (worlds[i].worldNumber == worldNumber) return i;
        }
        return 0;
    }

    void SnapTo(int slot) {
        transform.position = Target(slot);
    }

    Vector3 Target(int slot) {
        float z = worlds.Length > 0 && worlds[slot].placement != null ? worlds[slot].placement.position.z : 0f;
        return new Vector3(cameraX, cameraY, z);
    }

    static void SetLight(WorldSlot w, float intensity) {
        if (w.worldLight != null) w.worldLight.intensity = intensity;
        if (w.snowLight != null) w.snowLight.intensity = intensity * 4f;
    }

    IEnumerator Unlock(int slot) {
        WorldSlot w = worlds[slot];
        index = slot - 1;
        yield return new WaitForSeconds(1f);
        index = slot;
        if (w.lockSign != null) {
            StartCoroutine(HideAfter(w.lockSign, 1f));
        }
        if (w.snow != null) w.snow.Begin();
        for (float t = 0f; t < unlockTime; t += Time.deltaTime) {
            SetLight(w, Mathf.Lerp(0f, w.litIntensity, t / unlockTime));
            yield return null;
        }
        SetLight(w, w.litIntensity);
    }

    static IEnumerator HideAfter(Renderer r, float seconds) {
        yield return new WaitForSeconds(seconds);
        r.enabled = false;
    }

    void Update() {
        if (worlds == null || worlds.Length == 0) return;

        if (!choosing && !SettingsScreen.IsOpen) {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Move(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Move(1);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) {
                Choose(index);
            }
            if (Input.GetMouseButtonDown(0)) pressed = !Level.IsOverControl(Input.mousePosition); // a button
            if (Input.GetMouseButtonUp(0)) {
                // Not one held since the level or map before, which would open a world by itself.
                if (pressed) ClickWorld(Input.mousePosition);
                pressed = false;
            }
        } else {
            pressed = false;
        }

        transform.position = Vector3.Lerp(transform.position, Target(index), snapSpeed * Time.deltaTime);
        RefreshHud();
    }

    void Move(int step) {
        int next = Mathf.Clamp(index + step, 0, worlds.Length - 1);
        if (next != index) {
            index = next;
            if (arrowSound != null) arrowSound.Play();
        }
    }

    void ClickWorld(Vector3 screenPos) {
        if (cam == null) return;
        RaycastHit hit;
        if (!Physics.Raycast(cam.ScreenPointToRay(screenPos), out hit, 2000f)) return;
        for (int i = 0; i < worlds.Length; i++) {
            Transform p = worlds[i].placement;
            if (p != null && (hit.transform == p || hit.transform.IsChildOf(p))) {
                if (i == index) {
                    Choose(i);
                } else {
                    Move(i - index);
                }
                return;
            }
        }
    }

    void Choose(int slot) {
        WorldSlot w = worlds[slot];
        if (!w.unlocked || choosing) return;
        StartCoroutine(LoadWorld(w));
    }

    IEnumerator LoadWorld(WorldSlot w) {
        choosing = true;
        if (chooseSound != null) chooseSound.Play();
        if (w.snow != null) w.snow.Shake(shakeStrength, shakeTime);
        if (w.anim != null) w.anim.Play();
        yield return new WaitForSeconds(chooseDelay);
        if (music != null) yield return MusicPlayer.FadeOut(music, musicFadeTime);
        AppController.Instance.LoadWorldMap(w.worldNumber);
    }

    // Arrows half way down the left and right edges, as in the original, and the world's name below.
    void BuildHud() {
        hud = MenuParts.AddCanvas("WorldSelectHud", 900);
        SceneManager.MoveGameObjectToScene(hud.gameObject, gameObject.scene);
        leftArrow = AddArrow("LeftArrow", HudShapes.ArrowLeft, 0f, -1);
        rightArrow = AddArrow("RightArrow", HudShapes.ArrowRight, 1f, 1);

        Image panel = MenuParts.AddImage(hud, "Title", HudShapes.Circle, MenuParts.PanelColor);
        panel.type = Image.Type.Sliced;
        panel.raycastTarget = false;
        MenuParts.Place(panel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, MenuParts.IconInset.y), new Vector2(900f, 170f));
        title = MenuParts.AddText(panel.transform, "", 60, TextAnchor.MiddleCenter);
        MenuParts.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(900f, 85f));
        hint = MenuParts.AddText(panel.transform, "", 42, TextAnchor.MiddleCenter);
        MenuParts.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(900f, 65f));
        RefreshHud();
    }

    Button AddArrow(string arrowName, Sprite sprite, float side, int step) {
        Image image = MenuParts.AddImage(hud, arrowName, sprite, Color.white);
        MenuParts.Place(image.rectTransform, new Vector2(side, 0.5f), new Vector2(MenuParts.IconInset.x * (1f - 2f * side), 0f), Vector2.one * 150f);
        return MenuParts.AddButton(image, () => Move(step), false);
    }

    void RefreshHud() {
        if (hud == null) return;
        bool show = !choosing && worlds != null && worlds.Length > 0;
        hud.gameObject.SetActive(show);
        if (!show) return;
        leftArrow.gameObject.SetActive(index > 0);
        rightArrow.gameObject.SetActive(index < worlds.Length - 1);
        WorldSlot w = worlds[index];
        title.text = "World " + w.worldNumber + ": " + ProgressManager.GetAnyWorldName(w.worldNumber);
        hint.text = w.unlocked ? "Click the world or press Enter to play" : "Locked";
    }
}
