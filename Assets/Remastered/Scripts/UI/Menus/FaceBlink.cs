using UnityEngine;
using UnityEngine.SceneManagement;
using L = Kubrik.Legacy;

// Plays a texture animation, as the original's Anibox.js did: every so often one of the object's
// materials steps through the frames of its texture, which stand side by side. Creatures, penguins and
// the worlds of the world select screen blink with it; the storm clouds' faces never stop (idleTime 0).
public class FaceBlink : MonoBehaviour {

    public int materialIndex;
    public int framesAcross = 4;
    public int framesDown = 1;
    public float framesPerSecond = 10f;
    [Tooltip("Seconds between blinks.")]
    public float idleTime = 4f;
    [Tooltip("Seconds before the first wait, so that creatures do not blink together.")]
    public float offsetTime;
    [Tooltip("The model shows the whole texture, so shrink it to one frame. Off: the model already shows one frame.")]
    public bool scaleToFrame;

    Material face;
    float time;
    int shown = -1;

    // Sets off the texture animations a scene's original objects had; their old scripts only hold data now.
    public static void StartBlinking(Scene scene) {
        foreach (GameObject root in scene.GetRootGameObjects()) {
            foreach (var old in root.GetComponentsInChildren<L.Anibox>(true)) {
                if (old.GetComponent<FaceBlink>() == null) Add(old.gameObject, old.faceimation);
            }
        }
    }

    // Null where there is nothing to animate: some of the originals had it switched off (material -1).
    public static FaceBlink Add(GameObject target, L.FaceimationDef from) {
        var r = target.GetComponent<Renderer>();
        if (from == null || r == null || from.materialId < 0 || from.materialId >= r.sharedMaterials.Length
            || from.uvAnimationTileX * from.uvAnimationTileY < 2 || from.framesPerSecond <= 0f) return null;
        var blink = target.AddComponent<FaceBlink>();
        blink.materialIndex = from.materialId;
        blink.framesAcross = from.uvAnimationTileX;
        blink.framesDown = from.uvAnimationTileY;
        blink.framesPerSecond = from.framesPerSecond;
        blink.idleTime = from.idleTime;
        blink.offsetTime = from.offsetTime;
        blink.scaleToFrame = from.scaleSize;
        return blink;
    }

    void Start() {
        face = GetComponent<Renderer>().materials[materialIndex];
        if (scaleToFrame) face.mainTextureScale = new Vector2(1f / framesAcross, 1f / framesDown);
        time = -offsetTime;
        Show(0);
    }

    void Update() {
        time += Time.deltaTime;
        int frames = framesAcross * framesDown;
        float cycle = idleTime + frames / framesPerSecond;
        if (time >= cycle) time %= cycle;
        Show(time < idleTime ? 0 : Mathf.Min((int)((time - idleTime) * framesPerSecond), frames - 1));
    }

    void Show(int frame) {
        if (frame == shown) return;
        shown = frame;
        face.mainTextureOffset = new Vector2((frame % framesAcross) / (float)framesAcross,
                                             1f - (1 + frame / framesAcross) / (float)framesDown);
    }
}
