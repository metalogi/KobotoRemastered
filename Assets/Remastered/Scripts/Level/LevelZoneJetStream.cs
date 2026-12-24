using UnityEngine;

// A jet of steam that lifts any creature in it, with or without tools, as the original's Jetstream
// did. The zone points along the object's forward axis. The push does not depend on the creature's
// speed, so a creature leaves the top fast and coasts on well above the stream.
public class LevelZoneJetStream : LevelZone {

    // The original's gravity force on a creature: 65 times its mass of 25.
    public const float OriginalWeight = 65f * 25f;

    [Tooltip("Push along the stream, in multiples of gravity (the original's JetForce of 7000 is 4.3).")]
    public float lift = 3f;
    [Tooltip("The steam, blowing from the bottom of the zone along it.")]
    public GameObject steamPrefab;

    void Start() {
        if (steamPrefab == null) return;
        // Not a child, as the stream can sit under a stretched platform.
        var steam = Instantiate(steamPrefab, transform.position, transform.rotation);
        steam.AddComponent<FollowTransform>().target = transform;
    }

    protected override void UpdateSensor(KobotoSensor kSense, Vector2 pointInZone) {
        kSense.jetLift += transform.forward * lift;
    }
}
