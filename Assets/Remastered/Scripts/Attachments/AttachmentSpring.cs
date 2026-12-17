using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Bounces the creature on landing (original Juncore.js spring section): the first bounce from a
// standing start is a fixed height, later bounces settle towards a preferred speed, and some
// forward speed is kept. Landing on a loose physics object shoves it down.
public class AttachmentSpring : AttachmentBase {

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
    bool firstBounce;
    bool charging;

    float bounceVelNormal;
    float bounceVelTangent;

    Quaternion landingRotation;

    Koboto owner;

    public override void OnAttachToKoboto(Koboto koboto) {
        base.OnAttachToKoboto(koboto);
        owner = koboto;
        firstBounce = true;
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

                landingRotation = Utils.TiltFromUpVector(sensors.upVector);
                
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
      

            if (charging && sensors.onGroundTime >= onGroundTime) {
                // Bounce!
                charging = false;
                firstBounce = false;

                moveForce.airMove = sensors.upVector * bounceVelNormal + sensors.groundForward * bounceVelTangent;
                moveForce.forceMode = ForceMode.VelocityChange;

            } else {
                moveForce.dynamicFriction = 1f;
                moveForce.staticFriction = 1f;

                moveForce.upRotation = landingRotation;
                moveForce.tiltStrength = 1f;

            }
        } else {
            moveForce.airMoveResponse = 1.5f;
            moveForce.airTiltResponse = 0.8f;
          
        }
    }
}
