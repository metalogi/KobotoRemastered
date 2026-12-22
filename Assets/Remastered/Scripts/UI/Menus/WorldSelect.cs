using System.Collections;
using UnityEngine;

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
        [System.NonSerialized] public bool unlocked;
    }

    public WorldSlot[] worlds;

    [Tooltip("How quickly the camera catches up with the chosen world (original 7).")]
    public float snapSpeed = 7f;
    [Tooltip("Seconds for a newly unlocked world's light to come up (original 4).")]
    public float unlockTime = 4f;
    [Tooltip("Seconds of the bounce before the map loads (original 1.1).")]
    public float chooseDelay = 1.1f;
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
        }

        index = SlotOf(pending > 0 ? pending : ProgressManager.CurrentWorldNumber);
        if (pending > 0 && index > 0) {
            // Start on the world just finished, then move on and open the next one.
            SnapTo(index - 1);
            StartCoroutine(Unlock(index));
        } else {
            SnapTo(index);
        }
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

        if (!choosing && !DebugScreen.IsOpen) {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Move(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Move(1);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) {
                Choose(index);
            }
            if (Input.GetMouseButtonDown(0)) pressed = true;
            if (Input.GetMouseButtonUp(0)) {
                // Not one held since the level or map before, which would open a world by itself.
                if (pressed && !OverArrow(Input.mousePosition)) ClickWorld(Input.mousePosition);
                pressed = false;
            }
        } else {
            pressed = false;
        }

        transform.position = Vector3.Lerp(transform.position, Target(index), snapSpeed * Time.deltaTime);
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
        if (w.anim != null) w.anim.Play();
        yield return new WaitForSeconds(chooseDelay);
        if (music != null) {
            float start = music.volume;
            for (float t = 0f; t < musicFadeTime; t += Time.deltaTime) {
                music.volume = Mathf.Lerp(start, 0f, t / musicFadeTime);
                yield return null;
            }
            music.volume = 0f;
        }
        AppController.Instance.LoadWorldMap(w.worldNumber);
    }

    // On-screen arrows, as in the original (left and right edges, half way down).
    Rect LeftArrow { get { return new Rect(20f, GUIScale.Height / 2f - 40f, 70f, 80f); } }
    Rect RightArrow { get { return new Rect(GUIScale.Width - 90f, GUIScale.Height / 2f - 40f, 70f, 80f); } }

    bool OverArrow(Vector3 mouse) {
        // Input.mousePosition is bottom-up in pixels; GUI rects are top-down in scaled units.
        Vector2 gui = new Vector2(mouse.x, Screen.height - mouse.y) / GUIScale.Scale;
        return (index > 0 && LeftArrow.Contains(gui)) || (index < worlds.Length - 1 && RightArrow.Contains(gui));
    }

    void OnGUI() {
        if (worlds == null || worlds.Length == 0 || choosing || DebugScreen.IsOpen) return;
        GUIScale.Apply();

        if (index > 0 && GUI.Button(LeftArrow, "<")) Move(-1);
        if (index < worlds.Length - 1 && GUI.Button(RightArrow, ">")) Move(1);

        WorldSlot w = worlds[index];
        string title = "World " + w.worldNumber + ": " + ProgressManager.GetAnyWorldName(w.worldNumber);
        title += w.unlocked ? "\nClick the world or press Enter to play" : "\nLocked";
        var style = new GUIStyle(GUIScale.Box);
        style.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(GUIScale.Width / 2f - 170f, GUIScale.Height - 80f, 340f, 56f), title, style);
    }
}
