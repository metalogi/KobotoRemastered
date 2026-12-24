using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class KobotoParameters : MonoBehaviour {

    public float groundMoveStength = 100f;
    public float groundMoveSpeed = 5f;
    public AnimationCurve groundAccelerationCurve;
    public float airMoveStrength = 10f;
    public float defaultDynamicFriction = 0.7f;
    public float defaultStaticFriction = 0.9f;
    public float defaultAirDrag = 0.1f;
    public float maxAirTilt = 45f;

    [Header("Turning to land (metres)")]
    [Tooltip("Furthest from the ground at which the creature starts turning to land on it; scales with speed up to this.")]
    public float alignToGroundMaxStartDist = 3f;
    [Tooltip("Distance from the ground at which the creature is fully turned to it.")]
    public float alignToGroundEndDist = 0.5f;
    [Tooltip("Distance from a ceiling at which ceiling-driving tools start turning the creature to it.")]
    public float alignToCeilingStartDist = 5f;
    [Tooltip("Distance from a ceiling at which the creature is fully turned to it.")]
    public float alignToCeilingEndDist = 2f;
    [Tooltip("With wheels: seconds before landing at which the creature starts turning to the surface it will land on.")]
    public float landingLookAhead = 0.35f;

    [Header("Leaning when pushed on the ground with nothing to move with")]
    [Tooltip("Lean at full push, in degrees. The creature does not move, only its model tips.")]
    public float groundLeanAngle = 12f;
    [Tooltip("How quickly it tips up towards that angle (higher is quicker).")]
    public float groundLeanResponse = 12f;
    [Tooltip("How hard it drops back when the push stops, in degrees per second squared.")]
    public float groundLeanFallAcceleration = 600f;
    [Tooltip("Fraction of the falling speed kept as a small bounce when it lands flat.")]
    [Range(0f, 0.8f)]
    public float groundLeanBounce = 0.25f;



}
