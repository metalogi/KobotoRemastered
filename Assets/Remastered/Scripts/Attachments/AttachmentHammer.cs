using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The hammer swings by itself whenever something breakable is in front of or below the creature,
// then waits before it can swing again (original HammerMuscle.js: detect range 10 units ahead,
// 1 s cooldown). It only breaks things during the active part of a swing.
public class AttachmentHammer : AttachmentBase, IBreaker {

    // Driven by the HammerSwing animation.
    public float swing;

    [Tooltip("Seconds into a swing when the hammer starts breaking things.")]
    public float breakStart = 0.1f;
    [Tooltip("Seconds into a swing when the hammer stops breaking things.")]
    public float breakEnd = 0.25f;

    [Tooltip("How far ahead of the creature (and below the hammer) breakables are noticed, in metres.")]
    public float detectRange = 1.5f;
    [Tooltip("Seconds after a swing before the hammer can swing again.")]
    public float cooldownTime = 1f;
    [Tooltip("Length of the swing animation, in seconds.")]
    public float swingTime = 0.65f;

    const string SwingState = "HammerSwing";

    float breakTimer;
    float cooldown;
    Rigidbody hammerBody;
    ConfigurableJoint hammerJoint;
    Animator animator;
    Koboto koboto;
    Vector3 restAnchor;
    AudioSource swingSound;

    public override void OnAttachToKoboto(Koboto koboto) {
        base.OnAttachToKoboto(koboto);
        this.koboto = koboto;
        hammerBody = GetComponent<Rigidbody>();
        hammerJoint = GetComponent<ConfigurableJoint>();
        animator = GetComponent<Animator>();
        swingSound = GetComponent<AudioSource>();
        hammerJoint.connectedBody = koboto.GetComponent<Rigidbody>();
        restAnchor = koboto.transform.InverseTransformPoint(transform.position);
        hammerJoint.connectedAnchor = restAnchor;
        if (koboto.Lean != null) {
            // Attached while leaning, the mount is already tipped.
            restAnchor = koboto.Lean.Untip(restAnchor);
        }
        // Attaching plays one swing (the animation's default state), as before.
        breakTimer = 0f;
        cooldown = swingTime;
    }

    public void FixedUpdate() {
        if (hammerJoint == null) {
            return;
        }
        // Follow the creature's model as it leans; left behind, the joint would drag the creature.
        float leanAngle = 0f;
        if (koboto != null && koboto.Lean != null) {
            leanAngle = koboto.Lean.Angle;
            Vector3 anchor = koboto.Lean.Tip(restAnchor);
            if (hammerJoint.connectedAnchor != anchor) {
                hammerJoint.connectedAnchor = anchor;
            }
        }
        hammerJoint.targetRotation = Quaternion.Euler(-swing * 90 - leanAngle, 0, 0);
        breakTimer += Time.fixedDeltaTime;

        if (cooldown > 0f) {
            cooldown -= Time.fixedDeltaTime;
        } else if (koboto != null && koboto.currentState == KobotoState.Alive && BreakableNearby()) {
            Swing();
        }
    }

    void Swing() {
        breakTimer = 0f;
        cooldown = swingTime + cooldownTime;
        if (swingSound != null) swingSound.Play();
        if (animator != null) {
            animator.Play(SwingState, 0, 0f);
        }
    }

    // Looks ahead of the creature, down from a point ahead, and straight down, like the original.
    bool BreakableNearby() {
        Transform k = koboto.transform;
        Vector3 origin = k.position;
        Vector3 forward = k.forward;
        if (koboto.GetSpeed() > 0.1f) {
            forward = Vector3.Dot(koboto.GetVelocity(), Vector3.forward) >= 0f ? Vector3.forward : Vector3.back;
        }
        return HitsBreakable(origin, forward, detectRange)
            || HitsBreakable(origin + forward * detectRange, Vector3.down, detectRange)
            || HitsBreakable(origin, Vector3.down, detectRange);
    }

    static bool HitsBreakable(Vector3 origin, Vector3 direction, float distance) {
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Collide)) {
            if (hit.collider.GetComponentInParent<LevelObjectBreakableGroup>() != null
                || hit.collider.GetComponentInParent<LevelObjectBreakable>() != null) {
                return true;
            }
        }
        return false;
    }

    public bool IBreakerActive()
    {
        return breakTimer > breakStart && breakTimer <= breakEnd;
    }
}
