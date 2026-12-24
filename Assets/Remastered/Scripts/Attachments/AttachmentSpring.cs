using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Bounces the creature on landing (original Juncore.js spring section): the first bounce from a
// standing start is a fixed height, later bounces settle towards a preferred speed, and some
// forward speed is kept. Landing on a loose physics object shoves it down.
// The coil squashes on landing, holds while the spring charges, then stretches and wobbles back
// as it launches, with the original "boing" (spring.wav, KobotoSounds.springBoing).
public class AttachmentSpring : AttachmentBase {

    [Header("Look and sound")]
    [Tooltip("The coil mesh that squashes and stretches. Found automatically if empty.")]
    public Transform coil;
    [Tooltip("Coil height multiplier over time. Keys copied from the original spring model's Take 001; the second key is the squash held while charging.")]
    public AnimationCurve squashStretch = DefaultSquashStretch();
    [Tooltip("Played as the spring launches.")]
    public AudioClip bounceSound;
    [Range(0f, 1f)]
    public float bounceVolume = 1f;
    // Mixer group for the bounce sound's source, which is made at runtime (the SFX group).
    public UnityEngine.Audio.AudioMixerGroup bounceOutput;

    [Header("Bounce")]


    [Tooltip("Bounce speed the spring settles towards, in m/s.")]
    public float preferredBounceSpeed = 18f;
    [Tooltip("First bounce from standing, as a fraction of the preferred speed (original 0.8).")]
    public float firstBounceFactor = 0.8f;
    [Tooltip("How far each bounce moves from the landing speed towards the preferred speed (0-1; original 0.6).")]
    public float settle = 0.8f;
    [Tooltip("Fraction of forward speed kept through a bounce.")]
    public float keepForwardSpeed = 0.35f;
    [Tooltip("Downward shove given to a loose physics object landed on, per unit of landing speed and creature mass (original 0.5).")]
    public float pushFactor = 0.5f;

    [Tooltip("Seconds on the ground before the spring releases.")]
    public float onGroundTime = 0.5f;

    [Header("Air control")]
    [Tooltip("Strength of the move input at the top of a bounce (vertical speed 0). It is 1 while rising at the launch speed or faster, and fades between.")]
    public float apexSpeedMultiplier = 0.6f;
    [Tooltip("Strength of the move input once falling as fast as the bounce launched, or faster.")]
    public float fallSpeedMultiplier = 0.1f;

    // Upward speed of the latest bounce launch; 0 before the first bounce.
    float launchSpeed;

    bool firstBounce;
    bool charging;

    float bounceVelNormal;
    float bounceVelTangent;

    Quaternion landingRotation;

    Koboto owner;

    AudioSource sound;
    Vector3 coilRestPosition;
    Vector3 coilRestScale;
    float coilTop;
    float animTime = -1f;   // < 0: coil at rest
    bool holdSquash;

    // Original keys (spring_fbx.fbx, Take 001, Lcl Scaling Y 0.01 at rest): squash, stretch, wobble, settle.
    static AnimationCurve DefaultSquashStretch() {
        var curve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.042f, 0.4f),
            new Keyframe(0.083f, 2.1f),
            new Keyframe(0.125f, 0.6f),
            new Keyframe(0.375f, 1.2f),
            new Keyframe(0.542f, 1f));
        for (int i = 0; i < curve.length; i++) {
            curve.SmoothTangents(i, 0f);
        }
        return curve;
    }

    void Awake() {
        if (coil == null) {
            MeshFilter mf = GetComponentInChildren<MeshFilter>();
            coil = mf != null ? mf.transform : null;
        }
        if (coil != null) {
            coilRestPosition = coil.localPosition;
            coilRestScale = coil.localScale;
            MeshFilter mf = coil.GetComponent<MeshFilter>();
            // The original model scales about the top of the coil, where it meets the creature.
            coilTop = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.max.y : 0f;
        }
        if (bounceSound != null) {
            sound = gameObject.AddComponent<AudioSource>();
            sound.clip = bounceSound;
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            sound.volume = bounceVolume;
            sound.outputAudioMixerGroup = bounceOutput;
        }
    }

    public override void OnAttachToKoboto(Koboto koboto) {
        base.OnAttachToKoboto(koboto);
        owner = koboto;
        firstBounce = true;
    }

    float SquashTime {
        get { return squashStretch.length > 1 ? squashStretch[1].time : 0f; }
    }

    void Squash() {
        if (!holdSquash) {
            holdSquash = true;
            animTime = 0f;
        }
    }

    void Release(bool bounced) {
        if (holdSquash) {
            holdSquash = false;
            animTime = Mathf.Max(animTime, SquashTime);
        }
        if (bounced && sound != null) {
            sound.volume = bounceVolume;
            sound.Play();
        }
    }

    void Update() {
        if (coil == null || animTime < 0f) {
            return;
        }
        animTime += Time.deltaTime;
        if (holdSquash) {
            animTime = Mathf.Min(animTime, SquashTime);
        }
        float end = squashStretch.length > 0 ? squashStretch[squashStretch.length - 1].time : 0f;
        float s = 1f;
        if (!holdSquash && animTime >= end) {
            animTime = -1f;
        } else {
            s = squashStretch.Evaluate(animTime);
        }
        Vector3 scale = coilRestScale;
        scale.y *= s;
        coil.localScale = scale;
        // Keep the top of the coil fixed: only the bottom end moves.
        coil.localPosition = coilRestPosition + coil.localRotation * new Vector3(0f, coilTop * coilRestScale.y * (1f - s), 0f);
    }


    // How strongly the move input pushes the creature at this vertical speed. The input is at full
    // strength until the first bounce.
    public float InputMultiplier(float verticalSpeed) {
        if (launchSpeed <= 0.01f) {
            return 1f;
        }
        float t = Mathf.Clamp(verticalSpeed / launchSpeed, -1f, 1f);
        return t >= 0f
            ? Mathf.Lerp(apexSpeedMultiplier, 1f, t)
            : Mathf.Lerp(apexSpeedMultiplier, fallSpeedMultiplier, -t);
    }

    void PushLoosePhysicsObject(KobotoSensor sensors, Vector3 incoming) {
        Collider ground = sensors.localAboveGroundCollider;
        Rigidbody body = ground != null ? ground.attachedRigidbody : null;
        if (body == null || body.isKinematic || owner == null || body == owner.Body) {
            return;
        }
        float landingSpeed = Mathf.Max(0f, Vector3.Dot(-incoming, sensors.groundNormal));
        body.AddForceAtPosition(-sensors.groundNormal * pushFactor * landingSpeed * owner.Body.mass,
            sensors.localAboveGroundPoint, ForceMode.Impulse);
    }

    public override void ModifyMoveForce(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters) {
        if (sensors.onGround) {

            if (firstBounce) {
                charging = true;
                bounceVelNormal = preferredBounceSpeed * firstBounceFactor;
                bounceVelTangent = 0f;
                landingRotation = Utils.TiltFromUpVector(sensors.groundNormal);
                
            } else if (!charging && sensors.landedThisFrame){
                charging = true;
                Debug.Log("Land " + sensors.velocity);

                // Stand up to the ground while charging, however it landed: holding the landing
                // angle left it propped on its edge and bounced it off sideways.
                landingRotation = Utils.TiltFromUpVector(sensors.groundNormal);

                if (sensors.positionTrail.Count < 2 ) {
                    bounceVelNormal = preferredBounceSpeed * firstBounceFactor;
                    bounceVelTangent = 0f;
                } else {
                    Vector3 incoming = sensors.velocity;
                    bounceVelTangent = keepForwardSpeed * Vector3.Dot(incoming, sensors.groundForward);
                    float speed = incoming.magnitude;
                    bounceVelNormal = Mathf.Lerp(speed, preferredBounceSpeed, settle);
                    PushLoosePhysicsObject(sensors, incoming);
                }

            }
           
            moveForce.groundMove = Vector3.zero;
            moveForce.airMove = Vector3.zero;

            moveForce.upRotation = Utils.TiltFromUpVector(sensors.groundNormal);

            if (charging) {
                Squash();
            }

            if (charging && sensors.onGroundTime >= onGroundTime) {
                // Bounce!
                charging = false;
                firstBounce = false;
                Release(true);


                moveForce.airMove = sensors.upVector * bounceVelNormal + sensors.groundForward * bounceVelTangent;
                moveForce.forceMode = ForceMode.VelocityChange;
                launchSpeed = moveForce.airMove.y;

            } else {
                moveForce.dynamicFriction = 1f;
                moveForce.staticFriction = 1f;

                moveForce.upRotation = landingRotation;
                moveForce.tiltStrength = 1f;

            }
        } else {
            Release(false);
            moveForce.airMoveResponse = 1.5f * InputMultiplier(sensors.velocity.y);

            moveForce.airTiltResponse = 0.8f;
          
        }
    }
}
