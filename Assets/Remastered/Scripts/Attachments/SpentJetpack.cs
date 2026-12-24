using UnityEngine;

// A used-up jetpack: falls away from the creature, fading out (the original's FadeOut.js).
public class SpentJetpack : MonoBehaviour {

    [Tooltip("Seconds until it has faded away.")]
    public float fadeTime = 1f;

    Material material;
    float age;

    public void Throw(Vector3 creatureVelocity) {
        var body = GetComponent<Rigidbody>();
        body.linearVelocity = 0.5f * creatureVelocity;
        body.angularVelocity = 5f * Random.insideUnitSphere;
    }

    void Awake() {
        material = GetComponent<Renderer>().material;
    }

    void Update() {
        age += Time.deltaTime;
        if (age >= fadeTime) {
            Destroy(gameObject);
            return;
        }
        Color colour = material.color;
        colour.a = 1f - age / fadeTime;
        material.color = colour;
    }

    void OnDestroy() {
        Destroy(material);
    }
}
