using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

public class AttachmentJetpack : AttachmentBase {

    [System.NonSerialized] public int count;

    Koboto koboto;
    float burnTimeLeft;
    [Tooltip("Length of one burn, in seconds.")]
    public float totalBurnTime = 0.9f;
    [Tooltip("Peak thrust during a burn.")]
    public float maxThrust = 350f;
    [Tooltip("Sideways force from tilting during a burn.")]
    public float airControl = 120f;
    [Tooltip("Lean angle from tilting during a burn, in degrees.")]
    public float airTilt = 25f;

    [Tooltip("The pack itself: shown only while it burns, as each one is used once.")]
    public MeshRenderer packModel;
    [Tooltip("Falls away from the creature when a burn ends.")]
    public SpentJetpack spentPrefab;

    Animator animator;
    AudioSource burnSound;


    public void JetpackButtonPressed()
    {
        if (count > 0 && burnTimeLeft <= 0)
        {
            burnTimeLeft = totalBurnTime;

            count--;
            Debug.Log("Firing jetpack");
            animator.Play("Fire");
            burnSound.Play();
            ShowNewPack();
            Koboto.Events.Trigger(KEventEnum.FiredJetpack, koboto);
        }
        else if (count <= 0)
        {
            Sfx.Play(ESound.Error);
        }
    }

    void ShowNewPack()
    {
        packModel.enabled = true;
        Vector2 button;
        float buttonSize;
        GameManager game = GameManager.Instance;
        if (game != null && game.currentLevel != null && game.gameUI.LocateButton(attachmentType, out button, out buttonSize))
        {
            ToolFlight.Launch(packModel, game.currentLevel.cameraController.mainCamera, button, buttonSize);
        }
    }

    void DropSpentPack()
    {
        packModel.enabled = false;
        Transform pack = packModel.transform;
        Instantiate(spentPrefab, pack.position, pack.rotation).Throw(koboto.Body.linearVelocity);
    }

    public void PickupFuel()
    {
        count++;
        Koboto.Events.Trigger(KEventEnum.PickedUpJetpack, koboto);
    }

    public override void OnAttachToKoboto(Koboto koboto)
    {
        base.OnAttachToKoboto(koboto);
        this.koboto = koboto;
        animator = GetComponent<Animator>();
        burnSound = GetComponent<AudioSource>();
        packModel.enabled = false;
    }

    public override void ModifyMoveForce(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters)
    {
        if (burnTimeLeft <= 0)
        {
            return;
        }

        float t = 1f - burnTimeLeft / totalBurnTime; // normalized time

        Func<float, float> f_sin = (float s) => Mathf.Sin(s * Mathf.PI);
        Func<float, float> f_parab = (float s) => 1 - (s - 1) * (s - 1);
        Func<float, float, float> f_skewedSin = (float s, float skew) => f_sin(Mathf.Lerp(t, f_parab(t), skew));

        t = f_skewedSin(t, 0.5f);
        

        moveForce.airMove = sensors.upVector * maxThrust * t;
       
        burnTimeLeft -= Time.fixedDeltaTime;

        moveForce.tiltAngle = airTilt * input.move;
        moveForce.tiltStrength = 0.2f;
        moveForce.airDrag = 1f;
        moveForce.airMove += sensors.forwardVector * input.move * airControl;

        moveForce.airForcesSet = true;


        if (burnTimeLeft <= 0)
        {
            burnTimeLeft = 0f;
            Debug.Log("Jetpack done");
            DropSpentPack();
        }
    }

}
