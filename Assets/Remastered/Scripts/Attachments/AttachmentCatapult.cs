using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ported from the original CatapultMuscle.js. Mounted on the back of a creature, it works by
// itself: when another creature comes within range behind it, it flings that creature up and
// over (mostly upwards, a little back towards the catapult), then needs time to reset.
// It flings creatures only, as the original did.
public class AttachmentCatapult : AttachmentBase {

    [Tooltip("The part that flips when the catapult fires (the model).")]
    public Transform arm;

    [Tooltip("How far behind the creature the catapult notices another creature, in metres (original 14 units).")]
    public float detectRange = 1.4f;
    [Tooltip("Launch speed added to the flung creature, in m/s.")]
    public float launchSpeed = 14f;
    [Tooltip("Upward part of the launch direction (original 1.2).")]
    public float upward = 1.2f;
    [Tooltip("Part of the launch direction back over the catapult (original 0.2).")]
    public float overCatapult = 0.2f;
    [Tooltip("Fraction of the target's own velocity kept (original 0.85). A falling target's downward speed is reversed to a small upward one first.")]
    public float keepVelocity = 0.85f;
    [Tooltip("The target is lifted by this much before launch so it clears the catapult, in metres (original 8 units).")]
    public float liftBeforeLaunch = 0.8f;
    [Tooltip("Seconds the arm takes to come back down after firing (original 0.5).")]
    public float flipTime = 0.5f;
    [Tooltip("Seconds after the arm is down before it can fire again (original 1).")]
    public float regenTime = 1f;
    [Tooltip("How far the arm flips when firing, in degrees (original 45). Flip the sign if it turns the wrong way.")]
    public float flipAngle = 45f;

    Koboto owner;
    AudioSource sound;
    Quaternion armRest;
    float activeTime;


    public override void OnAttachToKoboto(Koboto koboto) {
        base.OnAttachToKoboto(koboto);
        owner = koboto;
        sound = GetComponent<AudioSource>();
        if (arm == null) arm = transform;
        armRest = arm.localRotation;
        activeTime = 0f;

    }

    void FixedUpdate() {
        if (owner == null || owner.currentState != KobotoState.Alive) {
            return;
        }

        if (activeTime > 0f) {
            // Snap up, then come back down over flipTime, then wait regenTime.
            float angle = activeTime > regenTime ? (activeTime - regenTime) / flipTime * flipAngle : 0f;
            arm.localRotation = armRest * Quaternion.Euler(-angle, 0f, 0f);
            activeTime -= Time.fixedDeltaTime;
            return;
        }

        Koboto target = FindTarget();
        if (target != null) {
            Fling(target);
        }
    }

    // The catapult faces away from the creature (Back mount), so look along its forward axis.
    Vector3 LookDirection {
        get {
            Vector3 d = transform.forward;
            d.x = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : -owner.transform.forward;
        }
    }

    Koboto FindTarget() {
        Vector3 dir = LookDirection;
        Koboto best = null;
        float bestDistance = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(transform.position, dir, detectRange, ~0, QueryTriggerInteraction.Ignore)) {
            Koboto k = hit.collider.GetComponentInParent<Koboto>();
            if (k == null || k == owner || k.currentState != KobotoState.Alive || k.IsPassenger) continue;
            if (hit.distance < bestDistance) {
                best = k;
                bestDistance = hit.distance;
            }
        }
        return best;
    }

    void Fling(Koboto target) {
        activeTime = regenTime + flipTime;
        if (sound != null) sound.Play();

        Rigidbody body = target.Body;
        if (body == null || body.isKinematic) {
            return;
        }
        Vector3 v = body.linearVelocity;
        if (v.y < 0f) v.y *= -0.2f;
        v *= keepVelocity;

        Vector3 launchDir = (upward * Vector3.up - overCatapult * LookDirection).normalized;
        body.position += Vector3.up * liftBeforeLaunch;
        body.linearVelocity = v + launchDir * launchSpeed;
    }

    public override void OnRemoveFromKoboto(Koboto koboto) {
        base.OnRemoveFromKoboto(koboto);
        if (arm != null) arm.localRotation = armRest;
    }
}
