using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AttachmentParachute : AttachmentBase {

    public GameObject chute;
    public GameObject pack;
    public AudioSource openSound;
    public AudioSource closeSound;

    [Tooltip("Opens when falling faster than this, in m/s (downwards is negative).")]
    public float downSpeedForOpen = -0.2f;
    [Tooltip("Fall speed the open chute holds, in m/s.")]
    public float terminalVelocity = -0.1f;
    [Tooltip("Does not open when the ground is closer than this below, in metres (original 20 units = 2 m).")]
    public float minOpenHeight = 2f;
    [Tooltip("Sideways force from tilting while the chute is open.")]
    public float airControl = 120f;
    [Tooltip("Lean angle from tilting while the chute is open, in degrees.")]
    public float airTilt = 25f;
    public float dragP = 5f;
    public float dragD = 0.1f;

    bool open;
    PDController dragControl;


    public override void OnAttachToKoboto(Koboto koboto)
    {
        base.OnAttachToKoboto(koboto);
        dragControl = new PDController(dragP, dragD);
        chute.SetActive(false);

    }

    public override void OnRemoveFromKoboto(Koboto koboto)
    {
        base.OnRemoveFromKoboto(koboto);
        koboto.ResetCenterOfMass();
    }

    public override void UpdateKoboto(Koboto koboto, KobotoSensor sensor)
    {
        base.UpdateKoboto(koboto, sensor);
        bool shouldOpen = false;
        bool shouldClose = false;
        shouldClose |= sensor.onGround;
        shouldClose |= sensor.onCeiling;

        shouldClose |= sensor.velocity.y > 0f;

        bool groundTooClose = sensor.aboveGround && sensor.heightAboveGround < minOpenHeight;
        shouldOpen = !shouldClose && !groundTooClose && sensor.velocity.y < downSpeedForOpen;

     //   Debug.Log("speed " + sensor.velocity.y + " should open " + shouldOpen + " should close " + shouldClose);

        if (!open && shouldOpen)
        {
            Open(koboto);
        }
        else if (open && shouldClose)
        {
            Close(koboto);
        }
    }

    void Open(Koboto k)
    {
        Debug.Log("Open");
        pack.SetActive(false);
        chute.SetActive(true);
        if (openSound != null) openSound.Play();
        open = true;
        k.SetCenterOfMassOffset(Vector3.up * 3f);
    }

    void Close(Koboto k)
    {
        Debug.Log("Close");
        pack.SetActive(true);
        chute.SetActive(false);
        if (closeSound != null) closeSound.Play();
        open = false;
        k.ResetCenterOfMass();
    }

    public override void ModifyMoveForce(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters)
    {
        if (!open)
        {
            return;
        }
        float speedError = terminalVelocity - sensors.velocity.y;
        float upDragForce = dragControl.Update(speedError, Time.fixedDeltaTime);

      //  float upDragForce = 15f;
      //  Debug.Log("Up force " + upDragForce);

        moveForce.tiltAngle = airTilt * input.move;
        moveForce.tiltStrength = 0.2f;
        moveForce.airDrag = 1f;
        moveForce.airMove += Vector3.up * upDragForce + sensors.forwardVector * input.move * airControl;
        moveForce.airMove += sensors.windSpeed;
        moveForce.airForcesSet = true;

        
    }
}
