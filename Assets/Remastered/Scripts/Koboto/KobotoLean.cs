using UnityEngine;

// The reaction of a creature that is pushed along the ground but has nothing to move with: its model
// tips towards the push about the bottom edge on that side, and drops back when the push stops.
// Only the model moves. The body and its collider stay put, so this never moves the creature.
public class KobotoLean {

    // Speed (degrees/s) under which the model stops bouncing and rests on the ground.
    const float MinBounceSpeed = 10f;

    readonly Transform model;
    readonly Vector3 restPosition;
    readonly Quaternion restRotation;
    // From the creature's origin to the space the model is placed in (the rotate pivot).
    readonly Vector3 spaceOffset;
    readonly float baseHeight;
    readonly float baseCentre;
    readonly float halfDepth;

    float side = 1f;
    float amount;
    float speed;

    // Degrees about the creature's right axis; positive leans forward (+z).
    public float Angle {
        get { return side * amount; }
    }

    // model must be a child of rotatePivot, and rotatePivot a child of the creature.
    public KobotoLean(Transform model, Transform rotatePivot, Vector3 boxCentre, Vector3 boxSize) {
        this.model = model;
        restPosition = model.localPosition;
        restRotation = model.localRotation;
        spaceOffset = rotatePivot.localPosition;
        baseHeight = boxCentre.y - 0.5f * boxSize.y;
        baseCentre = boxCentre.z;
        halfDepth = 0.5f * boxSize.z;
    }

    // targetAngle: signed degrees to lean to, 0 to drop back.
    public void Update(float targetAngle, KobotoParameters parameters, float dt) {
        if (amount <= 0f && speed <= 0f) {
            if (targetAngle == 0f) {
                return;
            }
            side = Mathf.Sign(targetAngle);
        }
        // Pushed the other way: drop flat first, then tip about the other edge.
        float target = Mathf.Max(0f, side * targetAngle);

        if (target > amount) {
            speed = (target - amount) * parameters.groundLeanResponse;
            amount = Mathf.Min(target, amount + speed * dt);
        } else {
            speed -= parameters.groundLeanFallAcceleration * dt;
            amount += speed * dt;
            if (amount <= target) {
                amount = target;
                bool bounces = target == 0f && -speed * parameters.groundLeanBounce > MinBounceSpeed;
                speed = bounces ? -speed * parameters.groundLeanBounce : 0f;
            }
        }

        model.localPosition = Tip(restPosition + spaceOffset) - spaceOffset;
        model.localRotation = Rotation * restRotation;
    }

    // Where a point fixed to the model is now, given where it is at rest (both in the creature's space).
    public Vector3 Tip(Vector3 restPoint) {
        return Edge + Rotation * (restPoint - Edge);
    }

    // The reverse of Tip.
    public Vector3 Untip(Vector3 point) {
        return Edge + Quaternion.Inverse(Rotation) * (point - Edge);
    }

    Quaternion Rotation {
        get { return Quaternion.AngleAxis(Angle, Vector3.right); }
    }

    Vector3 Edge {
        get { return new Vector3(0f, baseHeight, baseCentre + side * halfDepth); }
    }
}
