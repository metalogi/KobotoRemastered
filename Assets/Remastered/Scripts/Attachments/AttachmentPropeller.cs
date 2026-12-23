using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AttachmentPropeller : AttachmentBase {

    public float maxHeight = 15f;
    public float targetHeight = 10f;
    public float strength = 100f;
    public float motorP = 5f;
    public float motorD = 0.5f;

    public float lift = 1f;

    public float visualBladeSpeedMax = 50f;
    public float visualBladeSpeedMin = 20f;
    public float visualBladeSpeedSlowdown = 8f;

    [Tooltip("How much wind zones push the propeller (the original added wind to its forward speed).")]
    public float windResponse = 1f;
    public Transform bladeTransform;
    public GameObject dustVFX;
    [Tooltip("The engine loop. Its volume is the loudest it gets.")]
    public AudioSource engine;

    float motorForce;

    bool resetMotor;
    PDController motorControl;
    float bladeSpeed;
    LoopSound engineSound;

    bool overGround;
    Vector3 groundPoint;
    Vector3 groundVector;

    public override void OnAttachToKoboto (Koboto koboto)
    {
        base.OnAttachToKoboto (koboto);
        motorControl = new PDController(motorP, motorD);
        // Upright on the creature's Top mount (a world-space reset left it tilted when the
        // creature was tilted as the propeller went on).
        bladeTransform.localRotation = Quaternion.identity;
        resetMotor = true; 
        dustVFX.SetActive(false);
        if (engine != null) engineSound = LoopSound.On(engine);
    }

    // Runs up as the blades do, works harder the more it has to lift, and winds down with them out of
    // reach of the ground (the original's engine went from 0.8 to 1.7 times its pitch).
    public override void UpdateKoboto(Koboto koboto, KobotoSensor sensor) {
        base.UpdateKoboto(koboto, sensor);
        if (engineSound == null || koboto.currentState != KobotoState.Alive) return;
        float running = Mathf.Clamp01(bladeSpeed / visualBladeSpeedMin);
        if (running < 0.05f) return;
        float effort = Mathf.InverseLerp(visualBladeSpeedMin, visualBladeSpeedMax, bladeSpeed);
        engineSound.Hold(running * Mathf.Lerp(0.85f, 1f, effort), Mathf.Lerp(0.8f, 1.5f, running) + 0.3f * effort);
    }

    public override void ModifyMoveForce(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters) {


        bool wasOverGround = overGround;
        bool overGroundLocal = sensors.localAboveGround && sensors.localGroundDist < maxHeight;
        bool overGroundVertical = sensors.aboveGround && sensors.heightAboveGround < maxHeight;

        overGround = overGroundLocal || overGroundVertical;

        if (overGround)
        {
            Vector3 point;
            if (overGround && overGroundLocal)
            {
                point = (sensors.aboveGroundPoint + sensors.localAboveGroundPoint) * 0.5f;
            }
            else
            {
                point = overGroundLocal ? sensors.localAboveGroundPoint : sensors.aboveGroundPoint;
            }
            if (!wasOverGround)
            {
                groundPoint = point;
            }
            else
            {
                groundPoint = Vector3.Lerp(groundPoint, point, 4f * Time.fixedDeltaTime);
            }

            groundVector =  groundPoint - sensors.positionTrail[0];
            float height = groundVector.magnitude;
          
            dustVFX.transform.position = groundPoint;
            dustVFX.SetActive(true);
           
            float heightError =  targetHeight - height;
           

            if (resetMotor) {
                motorControl.Reset(heightError);
                resetMotor = false;
            }

            motorForce = motorControl.Update(heightError, Time.fixedDeltaTime);

            float propSpeed = Mathf.Clamp01(motorForce/100f);
            bladeSpeed = Mathf.Lerp(visualBladeSpeedMin, visualBladeSpeedMax, propSpeed);


            moveForce.tiltAngle = 45f * input.move;
            moveForce.tiltStrength = 0.4f;
        } else {
            motorForce *= 1f - 0.2f * visualBladeSpeedSlowdown * Time.fixedDeltaTime;
            bladeSpeed *= 1f - visualBladeSpeedSlowdown * Time.fixedDeltaTime;
            dustVFX.SetActive(false);
        }

        moveForce.airMove = motorForce * strength * sensors.upVector;

        float glide = Mathf.Abs(Vector3.Dot(sensors.velocity, sensors.forwardVector));

        glide = Mathf.Clamp(glide, 0, 6f);

        Vector3 liftForce = glide * lift * sensors.upVector;

        moveForce.airMove += liftForce;
        moveForce.airMove += windResponse * sensors.windSpeed;
        moveForce.airForcesSet = true;

        bladeTransform.Rotate(Vector3.up * bladeSpeed, Space.Self);
    }

    public override void ModifyCameraPivot(ref Vector3 cameraPivotOffset)
    {
        float amount = 0.25f;
        float yAmount = 0.5f;
        cameraPivotOffset.Set(amount* groundVector.x, yAmount * groundVector.y, amount * groundVector.z);
    }

    public override void KobotoEnteredState(Koboto koboto, KobotoState state) {
        base.KobotoEnteredState(koboto, state);
        if (state != KobotoState.Alive) {
            dustVFX.SetActive(false);
            overGround = false;
        }
    }
}
