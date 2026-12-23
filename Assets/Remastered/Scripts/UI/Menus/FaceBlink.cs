using System.Collections;
using UnityEngine;

// Makes a creature blink, as the original's Anibox.js did: every so often one of its materials steps
// through the frames of its texture, which stand side by side.
public class FaceBlink : MonoBehaviour {

    public int materialIndex;
    public int framesAcross = 4;
    public int framesDown = 1;
    public float framesPerSecond = 10f;
    [Tooltip("Seconds between blinks.")]
    public float idleTime = 4f;
    [Tooltip("Seconds before the first wait, so that creatures do not blink together.")]
    public float offsetTime;

    IEnumerator Start() {
        Material face = GetComponent<Renderer>().materials[materialIndex];
        int frames = framesAcross * framesDown;
        yield return new WaitForSeconds(offsetTime);
        while (true) {
            yield return new WaitForSeconds(idleTime);
            for (int i = 0; i < frames; i++) {
                face.mainTextureOffset = new Vector2((i % framesAcross) / (float)framesAcross,
                                                     1f - (1 + i / framesAcross) / (float)framesDown);
                yield return new WaitForSeconds(1f / framesPerSecond);
            }
            face.mainTextureOffset = Vector2.zero;
        }
    }
}
