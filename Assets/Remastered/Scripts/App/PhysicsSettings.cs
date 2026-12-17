using UnityEngine;

// Game-wide physics tuning, loaded from Resources/Settings/PhysicsSettings and applied before
// the first scene loads. This asset, not ProjectSettings/DynamicsManager, is where gravity is set.
// Change it live in play mode with the physics debug panel (F2).
[CreateAssetMenu(menuName = "Koboto/Physics Settings")]
public class PhysicsSettings : ScriptableObject {

    public const string ResourcePath = "Settings/PhysicsSettings";

    // The original game's gravity, at the remaster's world scale (decision D9).
    public const float OriginalGravity = -9.08f;

    // What the remaster used from 2017 to 2026, tried on the first few levels only.
    public const float RemasterGravity = -15f;

    [Tooltip("Vertical gravity in m/s² (negative is down). Original game: -9.08. Earlier remaster: -15.")]
    public float gravity = OriginalGravity;

    static PhysicsSettings instance;

    public static PhysicsSettings Instance {
        get {
            if (instance == null) {
                instance = Resources.Load<PhysicsSettings>(ResourcePath);
            }
            return instance;
        }
    }

    public static float ConfiguredGravity {
        get { return Instance != null ? Instance.gravity : OriginalGravity; }
    }

    public static float CurrentGravity {
        get { return Physics.gravity.y; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplyAtStartup() {
        if (Instance == null) {
            Debug.LogWarning("No PhysicsSettings asset at Resources/" + ResourcePath + "; using the original gravity " + OriginalGravity);
        }
        SetGravity(ConfiguredGravity);
    }

    // Changes gravity for this play session only.
    public static void SetGravity(float g) {
        Physics.gravity = new Vector3(0f, g, 0f);
    }
}
