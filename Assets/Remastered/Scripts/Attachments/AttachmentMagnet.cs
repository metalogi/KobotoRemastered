using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The magnet points up from the creature's head.
// - Under a surface tagged "magnetic" it pulls the creature up to it, harder the closer it is.
// - Under another creature it pulls towards it too, and when close enough links the two, as in
//   the original (Juncore.js, magnet section): if the other creature has no tools, or has
//   DoubleWheels and is not stuck to a ceiling, it rides on top of this one; otherwise this
//   creature hangs underneath it (so a propeller creature can lift a magnet creature).
//   A hanging creature lets go when it touches the ground. Removing the magnet always unlinks.
public class AttachmentMagnet : AttachmentBase {

    [Header("Pull")]
    [Tooltip("Distance over which the magnet pulls, in metres. The pull grows as the gap closes.")]
    public float pullDistance = 12f;
    [Tooltip("Pull force at the edge of the range.")]
    public float pullMin = 10f;
    [Tooltip("Pull force when touching.")]
    public float pullMax = 400f;

    [Header("Linking creatures")]
    public bool linksCreatures = true;
    [Tooltip("Gap at which the magnet links to a creature above it (original: 25 units = 2.5 m).")]
    public float linkDistance = 2.5f;
    [Tooltip("Vertical spacing between the centres of linked creatures (original: 15 units = 1.5 m).")]
    public float linkSpacing = 1.5f;
    [Tooltip("Seconds after unlinking before the magnet can link again.")]
    public float relinkDelay = 0.75f;
    [Tooltip("A hanging creature lets go when ground is this close below its base.")]
    public float letGoGroundDistance = 0.15f;

    LineRenderer lineRenderer;
    Koboto owner;
    Koboto linked;
    bool ownerCarries;
    float relinkTimer;
    LoopSound beamSound;
    bool beamOn;

    public override void OnAttachToKoboto (Koboto koboto){
        base.OnAttachToKoboto (koboto);
        owner = koboto;
        lineRenderer = GetComponent<LineRenderer>();
        var source = GetComponent<AudioSource>();
        if (source != null) beamSound = LoopSound.On(source);
    }

    public override void OnRemoveFromKoboto(Koboto koboto) {
        base.OnRemoveFromKoboto(koboto);
        Unlink();
    }

    public override void KobotoEnteredState(Koboto koboto, KobotoState state) {
        base.KobotoEnteredState(koboto, state);
        if (state != KobotoState.Alive) {
            Unlink();
        }
    }

    void OnDestroy() {
        Unlink();
    }

    public override void UpdateKoboto(Koboto koboto, KobotoSensor sensors) {
        base.UpdateKoboto(koboto, sensors);
        if (linked == null) {
            HoldBeamSound(1f, 1f);
            return;
        }
        bool stillLinked = linked.currentState == KobotoState.Alive
            && (ownerCarries ? linked.Carrier == owner : owner.Carrier == linked);
        if (stillLinked && !ownerCarries && GroundBelow(owner)) {
            stillLinked = false; // the original passenger lets go once it is no longer airborne
        }
        if (!stillLinked) {
            Unlink();
            return;
        }
        ShowBeam(transform.position, linked.transform.position);
        // Softer and higher once linked, as in the original.
        HoldBeamSound(0.4f, 1.25f);
    }

    void HoldBeamSound(float level, float pitch) {
        if (beamOn && beamSound != null && owner.currentState == KobotoState.Alive) beamSound.Hold(level, pitch);
    }

    public override void ModifyMoveForce(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters) {
        relinkTimer -= Time.fixedDeltaTime;

        if (linked != null) {
            moveForce.airForcesSet = true;
            return;
        }
        // Otherwise the pull below is added on top of the usual air rules, so the creature keeps
        // the air control its other tools give it (setting airForcesSet here took it away: a spring
        // creature given a magnet in the air no longer answered left or right).

        Collider above;
        float gap;
        Vector3 abovePoint;
        FindAbove(sensors.upVector, out above, out gap, out abovePoint);
        Koboto other = above != null ? above.GetComponentInParent<Koboto>() : null;
        bool magneticSurface = above != null && above.CompareTag("magnetic");
        bool creatureAbove = linksCreatures && other != null && other.currentState == KobotoState.Alive && !other.IsPassenger;

        if (creatureAbove && relinkTimer <= 0f && gap < linkDistance) {
            Link(other);
            return;
        }

        if (magneticSurface || creatureAbove) {
            ShowBeam(transform.position, abovePoint);
            float t = Mathf.Clamp01((pullDistance - gap) / pullDistance);
            moveForce.airMove += sensors.upVector * Mathf.Lerp(pullMin, pullMax, t);
        } else {
            HideBeam();
        }
    }

    // The nearest solid thing above the creature's head, on any layer. The creature sensors only
    // see the Default layer, and creatures are on layer 8, so the magnet looks for itself.
    void FindAbove(Vector3 up, out Collider found, out float gap, out Vector3 point) {
        found = null;
        gap = float.MaxValue;
        point = Vector3.zero;
        float halfHeight = HalfHeight(owner);
        foreach (var hit in Physics.RaycastAll(owner.transform.position, up, halfHeight + pullDistance, ~0, QueryTriggerInteraction.Ignore)) {
            if (hit.collider.GetComponentInParent<Koboto>() == owner) continue;
            float g = hit.distance - halfHeight;
            if (g < gap) {
                gap = Mathf.Max(0f, g);
                found = hit.collider;
                point = hit.point;
            }
        }
    }

    static float HalfHeight(Koboto k) {
        foreach (var c in k.GetComponents<Collider>()) {
            if (c.enabled && !c.isTrigger) return c.bounds.extents.y;
        }
        return 0.5f;
    }

    void Link(Koboto other) {
        bool otherPassive = other.HasNoToolsExceptJetpack();
        bool otherFreeWheels = other.HasTool(EAttachmentType.DoubleWheels) && !other.OnCeiling;
        ownerCarries = otherPassive || otherFreeWheels;
        linked = other;
        if (ownerCarries) {
            other.RideOn(owner, linkSpacing);
        } else {
            owner.RideOn(other, -linkSpacing);
        }
    }

    void Unlink() {
        if (linked != null) {
            if (ownerCarries) {
                if (linked.Carrier == owner) linked.StopRiding();
            } else if (owner != null && owner.Carrier == linked) {
                owner.StopRiding();
            }
            linked = null;
            relinkTimer = relinkDelay;
        }
        HideBeam();
    }

    bool GroundBelow(Koboto k) {
        float halfHeight = HalfHeight(k);
        foreach (var hit in Physics.RaycastAll(k.transform.position, Vector3.down, halfHeight + letGoGroundDistance)) {
            if (hit.collider.isTrigger) continue;
            if (hit.collider.GetComponentInParent<Koboto>() != null) continue;
            return true;
        }
        return false;
    }

    void ShowBeam(Vector3 from, Vector3 to) {
        beamOn = true;
        if (lineRenderer == null) return;
        lineRenderer.enabled = true;
        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, from);
        lineRenderer.SetPosition(1, to);
    }

    void HideBeam() {
        beamOn = false;
        if (lineRenderer == null) return;
        lineRenderer.positionCount = 0;
        lineRenderer.enabled = false;
    }
}
