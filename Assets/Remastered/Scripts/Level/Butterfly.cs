using System.Collections;
using UnityEngine;

// World 3's butterflies (the original butterfly.js). Each Animation on the butterfly (the body,
// and each wing with its own flap clip) loops its clip, all starting together after a random wait
// of up to 3 s, so the butterflies of a level don't flap in step.
public class Butterfly : MonoBehaviour {

    public float maxStartDelay = 3f;

    IEnumerator Start() {
        yield return new WaitForSeconds(Random.value * maxStartDelay);
        foreach (var anim in GetComponentsInChildren<Animation>()) {
            if (anim.clip == null) continue;
            anim.wrapMode = WrapMode.Loop;
            anim[anim.clip.name].wrapMode = WrapMode.Loop;
            anim.Play(anim.clip.name);
        }
    }
}
