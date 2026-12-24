using UnityEngine;

// The snow in World 2's globe on the world select screen: port of the original SnowGlobe.js, whose
// particle system Unity has since removed. The flakes lie low in the globe, sifting down over the
// ground; Shake (choosing the world, or shaking the phone) throws them up and they fall again, and they
// drift to the side the phone is tilted to.
// The original threw flakes that left the globe back to the ground, so most of a shake was never seen.
// Here they bounce off the glass instead.
[RequireComponent(typeof(ParticleSystem))]
public class SnowGlobe : MonoBehaviour {

    public int flakes = 260;
    public Vector2 flakeSize = new Vector2(2f, 4.3f);
    [Tooltip("The ground's height above this object, and how far out from the middle the flakes start.")]
    public float groundHeight = 5f;
    public float groundRadius = 80f;
    [Tooltip("Flakes at rest start this far above the ground and sift down to it.")]
    public float restHeight = 8f;
    [Tooltip("The middle of the glass ball above this object, and its radius.")]
    public float glassHeight = 16.6f;
    public float glassRadius = 85f;
    [Tooltip("How hard flakes fall (original 40) and are pulled sideways by a tilted phone (original 20).")]
    public float gravity = 40f;
    public float tiltPull = 20f;
    [Tooltip("Slows flying flakes, as the water in a globe does (share of speed lost each second).")]
    public float drag = 1.5f;
    [Tooltip("How hard a shake of strength 1 knocks the flakes about.")]
    public float shakePush = 45f;
    [Tooltip("Shaking the phone counts above this (original 1.2).")]
    public float shakeThreshold = 1.2f;

    ParticleSystem system;
    ParticleSystem.Particle[] particles;
    Vector3[] velocity;
    float shakeStrength, shakeLength, shakeLeft;
    Vector3 smoothed;
    bool snowing;

    public bool Snowing { get { return snowing; } }

    // Fills the globe. It has no snow until its world is open, as in the original.
    public void Begin() {
        if (snowing) return;
        snowing = true;
        system = GetComponent<ParticleSystem>();
        particles = new ParticleSystem.Particle[flakes];
        velocity = new Vector3[flakes];
        for (int i = 0; i < flakes; i++) {
            particles[i].startColor = Color.white;
            particles[i].startSize = Random.Range(flakeSize.x, flakeSize.y);
            particles[i].startLifetime = particles[i].remainingLifetime = 100000f;
            Rest(i);
            particles[i].position += Vector3.down * Random.value * restHeight;
        }
        smoothed = Tilt();
        system.SetParticles(particles, flakes);
    }

    // A shake that dies away over the given time (the original's choosing a world: 15 for 0.5 s).
    public void Shake(float strength, float seconds) {
        shakeStrength = strength;
        shakeLength = shakeLeft = seconds;
    }

    // The flakes' heights above the ground, on average.
    public float AverageHeight() {
        if (!snowing) return 0f;
        float sum = 0f;
        for (int i = 0; i < flakes; i++) sum += particles[i].position.y;
        return sum / flakes - transform.position.y - groundHeight;
    }

    void Rest(int i) {
        Vector2 across = Random.insideUnitCircle * groundRadius;
        particles[i].position = transform.position + new Vector3(across.x, groundHeight + restHeight, across.y);
        velocity[i] = Vector3.zero;
    }

    // The phone's accelerometer, in g. Zero without one: some PCs report a sensor but give nonsense.
    static Vector3 Tilt() {
        Vector3 a = Input.acceleration;
        float g = a.magnitude;
        return g > 0.1f && g < 20f ? a : Vector3.zero;
    }

    void Update() {
        if (!snowing) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        // The camera looks along -x, so its right is +z.
        Vector3 tilt = Tilt();
        Vector3 pull = tilt != Vector3.zero
            ? new Vector3(0f, gravity * tilt.y, tiltPull * tilt.x)
            : new Vector3(0f, -gravity, 0f);
        smoothed = Vector3.Lerp(smoothed, tilt, 1f - Mathf.Exp(-10f * dt));

        float shake = Mathf.Abs(tilt.sqrMagnitude - smoothed.sqrMagnitude);
        if (shakeLeft > 0f) {
            shake += shakeStrength * shakeLeft / shakeLength;
            shakeLeft -= dt;
        }
        bool shaken = shake > shakeThreshold;

        Vector3 middle = transform.position + Vector3.up * glassHeight;
        float ground = transform.position.y + groundHeight;
        float keep = Mathf.Exp(-drag * dt);
        // Random knocks partly cancel out, so they add up with the square root of the time: this way a
        // shake throws the flakes as far at any frame rate.
        float knock = shaken ? shakePush * shake * Mathf.Sqrt(dt) : 0f;
        for (int i = 0; i < flakes; i++) {
            Vector3 v = velocity[i] + Random.onUnitSphere * knock;
            v = (v + pull * dt) * keep;
            Vector3 p = particles[i].position + v * dt;

            Vector3 fromMiddle = p - middle;
            if (fromMiddle.sqrMagnitude > glassRadius * glassRadius) {
                Vector3 n = fromMiddle.normalized;
                p = middle + n * glassRadius;
                float speed = Vector3.Dot(v, n);
                if (speed > 0f) v -= 1.4f * speed * n;
            }
            velocity[i] = v;
            particles[i].position = p;
            if (p.y < ground) {
                if (shaken) {
                    p.y = ground;
                    particles[i].position = p;
                    velocity[i].y = Mathf.Abs(v.y);
                } else {
                    Rest(i);
                }
            }
        }
        system.SetParticles(particles, flakes);
    }
}
