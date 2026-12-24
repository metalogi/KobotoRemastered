using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The hammer swings by itself whenever something breakable is in front of or below the creature, and
// keeps swinging, one swing after another, until nothing breakable is left there (the original
// HammerMuscle.js waited 1 s between swings). It only breaks things during the active part of a swing.
public class AttachmentHammer : AttachmentBase, IBreaker {

    // Driven by the HammerSwing animation.
    public float swing;

    [Tooltip("Seconds into a swing when the hammer starts breaking things.")]
    public float breakStart = 0.1f;
    [Tooltip("Seconds into a swing when the hammer stops breaking things.")]
    public float breakEnd = 0.25f;

    [Tooltip("How far ahead of the creature (and below the hammer) breakables are noticed, in metres.")]
    public float detectRange = 1.5f;
    [Tooltip("Seconds the hammer rests after a swing before it can swing again (0: no rest).")]
    public float cooldownTime = 0f;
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

        bool alive = koboto != null && koboto.currentState == KobotoState.Alive;
        if (alive && IBreakerActive()) {
            BreakableNearby(true); // floors that shatter, as the hammer comes down on them
        }

        if (cooldown > 0f) {
            cooldown -= Time.fixedDeltaTime;
        } else if (alive && BreakableNearby(false)) {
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

    // Looks the way the hammer faces and, like the original, the way the creature is moving. Only the
    // latter lost sight of the target between swings: each one knocks the creature back a little.
    // With strike, the first shattering floor found there is smashed.
    bool BreakableNearby(bool strike) {
        if (BreakableTowards(koboto.transform.forward, strike)) {
            return true;
        }
        return koboto.GetSpeed() > 0.1f
            && BreakableTowards(Vector3.Dot(koboto.GetVelocity(), Vector3.forward) >= 0f ? Vector3.forward : Vector3.back, strike);
    }

    // Looks ahead of the creature, down from a point ahead, and straight down, like the original.
    bool BreakableTowards(Vector3 forward, bool strike) {
        Vector3 origin = koboto.transform.position;
        return HitsBreakable(origin, forward, detectRange, strike)
            || HitsBreakable(origin + forward * detectRange, Vector3.down, detectRange, strike)
            || HitsBreakable(origin, Vector3.down, detectRange, strike);
    }

    static bool HitsBreakable(Vector3 origin, Vector3 direction, float distance, bool strike) {
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Collide)) {
            // Things already destroyed keep their colliders, as triggers, so they are still hit here.
            var piece = hit.collider.GetComponentInParent<LevelObjectBreakable>();
            if (piece != null) {
                if (!piece.IsDestroyed) return true;
                continue;
            }
            var shatter = hit.collider.GetComponentInParent<LevelObjectShatter>();
            if (shatter != null) {
                if (shatter.IsBroken) continue;
                if (strike) shatter.Break();
                return true;
            }
            var group = hit.collider.GetComponentInParent<LevelObjectBreakableGroup>();
            if (group != null && !group.IsBroken) return true;
        }
        return false;
    }

    public bool IBreakerActive()
    {
        return breakTimer > breakStart && breakTimer <= breakEnd;
    }
}
