using System.Collections;
using System.Collections.Generic;
using UnityEngine;



public class KobotoMoveForce {
    public Vector3 groundMove;
    public float dynamicFriction;
    public float staticFriction;

    public Vector3 airMove;
    public float airDrag;

    public float airMoveResponse;
    public float airTiltResponse;

    public Quaternion upRotation;
    public float tiltAngle;
    public float tiltStrength;

    // A sudden change of velocity (the spring's launch), kept apart from the forces: whichever tool
    // came after the spring added its force to the launch, and it was taken for metres per second.
    public Vector3 launch;

    public bool airForcesSet;
    public bool groundForcesSet;
    public bool alignToCeiling;
    // Turn to the surface it is about to land on in time to land flat (the wheels).
    public bool alignToLanding;
    // How quickly the input's tilt is taken up or let go (per second).
    public float tiltResponse;

    public bool useGravity;

    public void Clear(KobotoParameters parameters) {
        groundMove.Set(0,0,0);
        airMove.Set(0,0,0);
        upRotation = Quaternion.identity;
        tiltAngle = 0f;
        dynamicFriction = parameters.defaultDynamicFriction;
        staticFriction = parameters.defaultStaticFriction;
        airDrag = parameters.defaultAirDrag;
        launch.Set(0,0,0);
        airForcesSet = false;
        groundForcesSet = false;
        alignToCeiling = false;
        alignToLanding = false;
        tiltResponse = 4f;
        airMoveResponse = 0f;
        airTiltResponse = 0f;
        useGravity = true;
    }

    public Vector3 TotalForce() {
      //  Debug.Log("Ground: " + groundMove + " Air: " + airMove);
        return groundMove + airMove;
    }
}

public enum KobotoState {
    Asleep,
    Alive,
    Rescued,
    Dead
}

public enum KobotoDeath {
    Imapaled,
    Lost,
    Drowned,
    Squashed
}


public class Koboto : KobotoMonoRigidbody {

    public static KobotoEvents Events = KobotoEvents.CreateEventBus();

    public Transform kobotoTransform;
    public Transform rotatePivot;
    public BoxCollider boxCollider;
    public CapsuleCollider capsuleCollider;
    [HideInInspector]
    public KobotoSoundPlayer soundPlayer;

    public KobotoState currentState {get; private set;}
    float stateTime;

    Dictionary<EAttachmentTarget, Transform> attachmentTargetLookup;

    Dictionary<EAttachmentTarget, AttachmentBase> attachmentTargetContents;

    Dictionary<EAttachmentType, AttachmentBase> currentAttachments;

    List<EAttachmentType> attachmentOrder = new List<EAttachmentType>(){
        EAttachmentType.Jetpack,
        EAttachmentType.Wheels,
        EAttachmentType.Magnet,
        EAttachmentType.Spring,
        EAttachmentType.Propellor,
        EAttachmentType.DoubleWheels,
        EAttachmentType.Parachute
    };


    KobotoParameters parameters;

    Collider activeCollider;

    // The middle of the body (the transform is at the feet).
    public Vector3 Center {
        get { return activeCollider != null ? activeCollider.bounds.center : transform.position; }
    }
    PhysicsMaterial physMat;
    Vector3 colliderBaseCenter;
    Vector3 colliderBaseSize;

    Vector3 colliderCenterTarget;
    Vector3 colliderSizeTarget;
    KobotoSensor sensors;
    KobotoMoveForce moveForce;
    KobotoLean lean;
    readonly RaycastHit[] leanHits = new RaycastHit[8];
    Vector3 cameraPivotOffset;
    Vector3 cameraPivotOffsetTarget;

    PIDController rotationController;
    // for testing pd values at runtime
    [SerializeField]
    float tiltControllerP = 6f;
    [SerializeField]
    float tiltControllerI = 0.05f;
    [SerializeField]
    float tiltControllerD = 0.8f;
    [SerializeField]
    bool tiltControllerEditParams;

    Quaternion upRotation;
    float tiltAngle;

    bool levelBoundsSet;
    Bounds levelBounds;
    List<LevelZone> levelZones;

    Transform defaultParent;

    bool doFixedUpdate;

    Vector3 defaultCom;

    // Set while this creature is carried by another (magnet link); see RideOn.
    Koboto carrier;

    // Walkable ground touched in the last physics step (from collision contacts), for righting a
    // creature that has come to rest on its side or edge, where the down probe cannot see the ground.
    bool touchingGround;
    Vector3 touchingGroundNormal;
    bool touchedGroundThisStep;
    Vector3 touchedGroundNormal;
    bool touchingWall;
    bool touchedWallThisStep;
    // Ground steeper than this is a wall, and leaning on it is not lying on it.
    const float MaxWalkableAngle = 60f;
    // Further than this from the ground's normal while touching it, the creature rights itself.
    const float ToppledAngle = 20f;
    // How quickly the input's tilt is let go when about to land on wheels (per second).
    const float LandingTiltResponse = 20f;

    protected override void Init(EGameState gameState) {
        parameters = GetComponent<KobotoParameters>();
        soundPlayer = GetComponent<KobotoSoundPlayer> ();

        rotationController = new PIDController(tiltControllerP, tiltControllerI, tiltControllerD);
      
        sensors = new KobotoSensor();
        moveForce = new KobotoMoveForce();
        colliderBaseCenter = boxCollider.center;
        colliderBaseSize = boxCollider.size;
        if (rotatePivot.childCount > 0) {
            lean = new KobotoLean(rotatePivot.GetChild(0), rotatePivot, boxCollider.center, boxCollider.size);
        }

        physMat = boxCollider.material;
        capsuleCollider.sharedMaterial = boxCollider.sharedMaterial;

        physMat.name = "KobotoPhysMat";

        upRotation = Quaternion.identity;
        tiltAngle = 0f;

        defaultCom = rb.centerOfMass;

        attachmentTargetContents = new Dictionary<EAttachmentTarget, AttachmentBase>();
        attachmentTargetLookup = new Dictionary<EAttachmentTarget, Transform>();
        currentAttachments = new Dictionary<EAttachmentType, AttachmentBase>();
        var attachPoints = GetComponentsInChildren<KobotoAttachPoint>();
        foreach (var point in attachPoints) {
            attachmentTargetLookup.Add(point.targetType, point.transform);
        }
        Transform front;
        if (!attachmentTargetLookup.ContainsKey(EAttachmentTarget.Back)
            && attachmentTargetLookup.TryGetValue(EAttachmentTarget.Front, out front)) {
            // Creature prefabs only have a Front mount; mirror it to make the Back one.
            var back = new GameObject("AttachBack").transform;
            back.SetParent(front.parent, false);
            Vector3 p = front.localPosition;
            back.localPosition = new Vector3(p.x, p.y, -p.z);
            back.localRotation = Quaternion.Euler(0f, 180f, 0f) * front.localRotation;
            attachmentTargetLookup.Add(EAttachmentTarget.Back, back);
        }

        doFixedUpdate = (gameState == EGameState.Play);
        SetupCollider ();
        defaultParent = transform.parent;
        Debug.Log("Koboto init in state: " + gameState);
    }



    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        Debug.Log("Koboto detected game state change : " + gameState);
        doFixedUpdate = (gameState == EGameState.Play);

        if (fromState == EGameState.Play) {
            soundPlayer.StopRoll ();
        }

       
    }

    public void ToggleAttachment(EAttachmentType type) {
        Debug.Log("Toggle attachment " + type);
        if (currentAttachments.ContainsKey(type)) {
            RemoveAttachmentOfType(type);
        } else {
            AddAttachment(type);
        }
    }

    public void JetpackButtonPressed()
    {
        var jetpack = GetAttachment<AttachmentJetpack>(EAttachmentType.Jetpack);
        if (jetpack == null) {
            Debug.LogWarning("Jetpack button pressed but " + name + " has no jetpack attached");
            Sfx.Play(ESound.Error);
            return;
        }
        jetpack.JetpackButtonPressed();
    }

    public void AddAttachment(EAttachmentType type) {


        AttachmentBase attachment = Attachments.CreateNewAttachment(type);
        if (attachment == null) {
            return;
        }
        EAttachmentTarget target = Attachments.AttachmentTarget(type);

        RemoveAttachmentFromTarget(target);

        Transform attachToTransform = GetAttachmentTargetTransform(target);
        attachment.transform.SetParent(attachToTransform, false);
        attachmentTargetContents[target] = attachment;
        currentAttachments[attachment.attachmentType] = attachment;

        Debug.Log("Adding attachment: " + type + " to " + target);
    
        SetupCollider();

        attachment.OnAttachToKoboto(this);
    }

    public void RemoveAttachmentFromTarget(EAttachmentTarget target) {
        AttachmentBase attachment = null;

        if (attachmentTargetContents.TryGetValue(target, out attachment)) {

            attachment.OnRemoveFromKoboto(this);
            attachment.Remove();
            EAttachmentType type = attachment.attachmentType;
            currentAttachments.Remove(type);
            attachmentTargetContents.Remove(target);
            SetupCollider();
            Debug.Log("Removeing attachment: " + type + " from " + target);

        }
    }

    public void RemoveAttachmentOfType(EAttachmentType type) {
        AttachmentBase attachment = null;
        if (currentAttachments.TryGetValue(type, out attachment)) {
            attachment.OnRemoveFromKoboto(this);
            attachment.Remove();
            EAttachmentTarget target = Attachments.AttachmentTarget(type);

            currentAttachments.Remove(type);
            attachmentTargetContents.Remove(target);
            SetupCollider();
        }
    }


    public Transform GetAttachmentTargetTransform(EAttachmentTarget target) {
        Transform t;
        if (attachmentTargetLookup.TryGetValue(target, out t) && t != null) {
            return t;
        }
        return transform;

    }

    public T GetAttachment<T>(EAttachmentType type) where T : AttachmentBase
    {
        if (currentAttachments.ContainsKey(type))
        {
            return (T)currentAttachments[type];
        }
        return null;
    }

    public bool HasTool(EAttachmentType type) {
        return currentAttachments != null && currentAttachments.ContainsKey(type);
    }

    // True if the creature has no tools other than the jetpack, which every creature gets on
    // jetpack levels (the original called such a creature "passive").
    public bool HasNoToolsExceptJetpack() {
        if (currentAttachments == null) return true;
        foreach (var type in currentAttachments.Keys) {
            if (type != EAttachmentType.Jetpack) return false;
        }
        return true;
    }

    public bool OnCeiling {
        get { return sensors != null && sensors.onCeiling; }
    }

    // The model's lean when pushed on the ground with nothing to move with (null without a model).
    public KobotoLean Lean {
        get { return lean; }
    }

    // True while the player pushes this creature but it is standing on the ground with nothing to move with.
    public bool PushedInPlace { get; private set; }

    public Rigidbody Body {
        get { return rb; }
    }

    public bool IsPassenger {
        get { return carrier != null; }
    }

    public Koboto Carrier {
        get { return carrier; }
    }

    // Carried by another creature: follows it rigidly, with no forces of its own, like the
    // original's parented "passenger". heightAboveCarrier is along the carrier's up axis
    // (negative hangs underneath).
    public void RideOn(Koboto newCarrier, float heightAboveCarrier) {
        if (newCarrier == null || newCarrier == this) return;
        carrier = newCarrier;
        rb.isKinematic = true;
        transform.SetParent(newCarrier.transform, true);
        transform.localPosition = new Vector3(0f, heightAboveCarrier, 0f);
        transform.localRotation = Quaternion.identity;
    }

    public void StopRiding() {
        if (carrier == null) return;
        Vector3 carrierVelocity = carrier.rb != null ? carrier.rb.linearVelocity : Vector3.zero;
        carrier = null;
        transform.SetParent(defaultParent, true);
        if (currentState == KobotoState.Alive || currentState == KobotoState.Asleep) {
            rb.isKinematic = false;
            rb.linearVelocity = carrierVelocity;
        }
    }

    public void SetLevelBounds(Bounds bounds) {
        levelBounds = bounds;
        levelBoundsSet = true;
    }

    public void SetLevelZones(List<LevelZone> zones)
    {
        levelZones = zones;
    }

    void SetupCollider() {
     
        var attachments = new List<AttachmentBase>(currentAttachments.Values);
        bool useCapsule = attachments.Count > 0 && !(attachments.TrueForAll((AttachmentBase a) => a.colliderType == EColliderType.Box));

        boxCollider.enabled = !useCapsule;
        capsuleCollider.enabled = useCapsule;
      
        if (useCapsule) {
            activeCollider = capsuleCollider;
        } else {
            activeCollider = boxCollider;
        }

        
    }



    public void Rescue(LevelObjectHome home) {
        SetState(KobotoState.Rescued);
        soundPlayer.Rescued();
        Koboto.Events.Trigger(KEventEnum.Rescued, this);
    }

    public void Kill(KobotoDeath deathType, Transform killer) {
        if (currentState != KobotoState.Dead) {
            soundPlayer.Died(deathType);
        }
        SetState(KobotoState.Dead);

        switch (deathType) {
        case KobotoDeath.Imapaled:
            StartCoroutine(ImpaleAnim(killer));
            break;
        case KobotoDeath.Drowned:
            StartCoroutine(DrownAnim());
            break;
        }
    }

    public void SetCenterOfMassOffset(Vector3 offset)
    {
        rb.centerOfMass = offset;
    }

    public void ResetCenterOfMass()
    {
        rb.centerOfMass = defaultCom;
    }

    IEnumerator ImpaleAnim(Transform impaler) {

        rb.isKinematic = true;

        Vector3 sink = -1.0f * impaler.up;

        rb.MoveRotation(rb.rotation * Quaternion.AngleAxis(Random.Range(-15f,15f), Vector3.right));

        while (currentState == KobotoState.Dead) {
            Vector3 pos = rb.position + sink * Time.deltaTime;
            sink *= 0.98f;
            rb.MovePosition(pos);
            yield return null;
        }
        yield break;
    }

    IEnumerator DrownAnim()
    {
        RemoveAttachmentOfType(EAttachmentType.Parachute);
        float drownStart = transform.position.y;
        rb.useGravity = false;
        rb.linearDamping = 3f;
      

        rb.centerOfMass += transform.up;

        rb.angularVelocity *= 5f;

        const float bouyency = 10f;

        while (currentState == KobotoState.Dead)
        {
            float depth = drownStart - transform.position.y;
            if (depth < 0)
                depth = 0;

            rb.AddForce(bouyency * depth * Vector3.up);

            yield return null;

        }
        yield break;
    }

    public void ParentToTransform(Transform t) {
        transform.parent = t;
    }
        

    public void SetState(KobotoState newState) {
        if (newState != currentState) {
            currentState = newState;
            stateTime = 0f;
        }
        if (newState != KobotoState.Alive) {
            StopRiding();
        }

        switch (currentState) {

        case KobotoState.Alive:
            if (carrier == null) {
                rb.isKinematic = false;
                ParentToTransform (defaultParent);
            }
            break;

        case KobotoState.Asleep:
            rb.isKinematic = false;
         
            break;

        case KobotoState.Rescued:
            rb.isKinematic = true;
            break;
        }
        foreach (var attachment in currentAttachments.Values) {
            attachment.KobotoEnteredState(this, newState);
        }
    }

    public float TimeInCurrentState() {
        return stateTime;
    }

    public float GetSpeed() {
        return sensors.velocity.magnitude;
    }

    public Vector3 GetVelocity() {
        return sensors.velocity;
    }

    public void GetCameraInfo(out Vector3 focus, out float dist, out float tilt)
    {
        focus = rotatePivot.position + cameraPivotOffset;
        dist = sensors.cameraPushOut;
        bool nearCeiling = sensors.onCeiling ||( sensors.closeToCeiling && sensors.distanceToCeiling < 1.5f);
        tilt = nearCeiling ? -18f : 0f;
    }

    public void Update() {
        if (currentGameState == EGameState.Play) {
            foreach (AttachmentBase attachment in currentAttachments.Values) {
                attachment.UpdateKoboto (this, sensors);
            }
        }
    }
        

    public void FixedUpdate() {

        PushedInPlace = false;
        if (!doFixedUpdate) {
            // The level ended while leaning: finish dropping back.
            if (currentGameState != EGameState.Paused && currentGameState != EGameState.Map) {
                UpdateLean(0f);
            }
            return;
        }

        float leanTarget = 0f;

        if (tiltControllerEditParams) {
            rotationController.AdjustPD (tiltControllerP, tiltControllerI, tiltControllerD);
        }

        cameraPivotOffset = Vector3.Lerp(cameraPivotOffset, cameraPivotOffsetTarget, Time.fixedDeltaTime * 4.0f);

        // Contacts reported after the last physics step.
        touchingGround = touchedGroundThisStep;
        touchingGroundNormal = touchedGroundNormal;
        touchedGroundThisStep = false;
        touchingWall = touchedWallThisStep;
        touchedWallThisStep = false;

        switch (currentState) {
        case KobotoState.Alive:
            if (carrier != null) {
                // Carried: keep the sensors current for the tools, but apply no forces.
                sensors.UpdateAll(kobotoTransform, activeCollider);
            } else {
                SetMoveForceFromInput();
                leanTarget = LeanTarget(InputManager.Instance.Read().move);
            }
            if (levelBoundsSet && !levelBounds.Contains(transform.position)) {
                Kill(KobotoDeath.Lost, null);
            }
            break;
        }
        UpdateLean(leanTarget);
        stateTime += Time.fixedDeltaTime;
    }

    void UpdateLean(float target) {
        if (lean != null) {
            lean.Update(target, parameters, Time.fixedDeltaTime);
        }
    }

    // How far to lean for this input: only standing on the ground, with no tool that is moving it
    // (wheels, a propeller, a firing jetpack, a linked magnet) or about to (the spring).
    float LeanTarget(float move) {
        move = Mathf.Clamp(move, -1f, 1f);
        if (Mathf.Abs(move) < 0.05f || !sensors.onGround
            || moveForce.groundForcesSet || moveForce.airForcesSet
            || HasTool(EAttachmentType.Spring)
            || Vector3.Angle(kobotoTransform.up, sensors.groundNormal) > ToppledAngle) {
            return 0f;
        }
        PushedInPlace = true;
        float side = Mathf.Sign(move);
        return side * Mathf.Min(Mathf.Abs(move) * parameters.groundLeanAngle, LeanRoom(side));
    }

    // The furthest it can lean to one side before its top edge meets a wall or another creature.
    float LeanRoom(float side) {
        Vector3 top = boxCollider.center + new Vector3(0f, 0.45f * boxCollider.size.y, 0f);
        float halfDepth = 0.5f * boxCollider.size.z;
        float height = boxCollider.size.y;
        int count = Physics.RaycastNonAlloc(kobotoTransform.TransformPoint(top), side * kobotoTransform.forward, leanHits,
            halfDepth + height, LayerMask.GetMask("Default", "Koboto"), QueryTriggerInteraction.Ignore);
        float room = height;
        for (int i = 0; i < count; i++) {
            if (!leanHits[i].collider.transform.IsChildOf(transform)) {
                room = Mathf.Min(room, Mathf.Max(0f, leanHits[i].distance - halfDepth));
            }
        }
        return Mathf.Asin(Mathf.Clamp01(room / height)) * Mathf.Rad2Deg;
    }

    void SetMoveForceFromInput() {

        moveForce.Clear(parameters);
        InputData inputData = InputManager.Instance.Read();

        sensors.UpdateAll(kobotoTransform, activeCollider);
        sensors.UpdateZones(levelZones);
        soundPlayer.UpdateAir(!sensors.onGround && !HasTool(EAttachmentType.Propellor), sensors.velocity, HasTool(EAttachmentType.Spring));

        cameraPivotOffsetTarget = Vector3.zero;

        foreach (var attachmentType in attachmentOrder) {
            if (currentAttachments.ContainsKey(attachmentType)) {
                AttachmentBase attachment = currentAttachments[attachmentType];
                attachment.ModifyMoveForce(moveForce, inputData, sensors, parameters);
                attachment.ModifyCameraPivot(ref cameraPivotOffsetTarget);
            }

        }
        
        ProcessMoveForce(moveForce, inputData, sensors, parameters);
        AlignToLanding(moveForce, sensors);
        RightIfToppled(moveForce, sensors);

        physMat.dynamicFriction = moveForce.dynamicFriction;
        physMat.staticFriction = moveForce.staticFriction;
        rb.linearDamping = moveForce.airDrag;

        rb.useGravity = moveForce.useGravity;


        rb.AddForce(moveForce.TotalForce());
        rb.AddForce(moveForce.launch, ForceMode.VelocityChange);
        rb.AddForce(sensors.jetLift * Physics.gravity.magnitude, ForceMode.Acceleration);
        

        upRotation = Quaternion.Lerp(upRotation, moveForce.upRotation, 0.5f);
        

        float targetAngle = Utils.AngleFromWorldUp(upRotation) + tiltAngle;


        float currentAngle = Utils.AngleFromWorldUp(kobotoTransform.up);


        float rotationAngleError = targetAngle - currentAngle;

        float correction = rotationController.Update(rotationAngleError, Time.fixedDeltaTime);

        rb.AddTorque(correction * Vector3.right);

        tiltAngle = Mathf.Lerp(tiltAngle, moveForce.tiltAngle, moveForce.tiltResponse * Time.fixedDeltaTime);


        float clampedTilt = Mathf.Clamp(tiltAngle + currentAngle, -75f, 75f) - currentAngle;

        rotatePivot.localRotation = Quaternion.Lerp(rotatePivot.localRotation, Quaternion.AngleAxis(moveForce.tiltStrength * clampedTilt, Vector3.right), 16f * Time.fixedDeltaTime);

    }

    public void ProcessMoveForce(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters) {
        if (sensors.onGround)
        {
            if (!moveForce.groundForcesSet)
            {
                moveForce.upRotation = Utils.TiltFromUpVector(sensors.groundNormal);
                moveForce.tiltAngle = 0f;
                moveForce.tiltStrength = 1f;
            }
        } else
        {
            if (!moveForce.airForcesSet)
            {
                float alignToGroundStartDist = Mathf.Min(0.75f + 0.25f * sensors.velocity.magnitude, parameters.alignToGroundMaxStartDist);
                float alignToGroundEndDist = parameters.alignToGroundEndDist;
                float alignToCeilingStartDist = parameters.alignToCeilingStartDist;
                float alignToCeilingEndDist = parameters.alignToCeilingEndDist;

                float speed = sensors.velocity.magnitude;

               // float alignStart = alignToGroundStartDist;
               // float alignEnd = alignToGroundEndDist;

                if (moveForce.alignToCeiling && sensors.inAirTime > 0f && speed > 0.1f
                 && sensors.closeToCeiling
                 && sensors.distanceToCeiling < alignToCeilingStartDist
                 && Vector3.Dot(sensors.velocity.normalized, sensors.closestCeilingNormal) < 0f)
                {

                    Quaternion ceilingAlign = Utils.TiltFromUpVector(-sensors.closestCeilingNormal);
                    Quaternion currentRot = Utils.TiltFromUpVector(sensors.upVector);
                    if (sensors.distanceToCeiling > alignToCeilingEndDist)
                    {
                        ceilingAlign = Quaternion.Lerp(currentRot, ceilingAlign, 24f * Time.fixedDeltaTime);
                    }
                    float t = Mathf.Clamp01((alignToCeilingStartDist - sensors.distanceToCeiling) / (alignToCeilingStartDist - alignToCeilingEndDist));
                    moveForce.upRotation = Quaternion.Lerp(sensors.airBaseRotation, ceilingAlign, t);
                    moveForce.tiltStrength = Mathf.Clamp01(1f - 8f * t);
                    moveForce.useGravity = false;
                    moveForce.airMove += 20.0f *  t * -sensors.closestCeilingNormal;

                    Debug.DrawRay(sensors.closestCeilingPoint, -3.0f * sensors.closestCeilingNormal, Color.yellow);
                }

                //align to ground if headed towards it
                else if (sensors.inAirTime > 0.5f
                    && speed > 0.1f
                    && sensors.closeToGround
                    && sensors.distanceToGround < alignToGroundStartDist
                    && Vector3.Dot(sensors.velocity.normalized, sensors.closestGroundNormal) < 0.1f)
                {

                    Quaternion groundAlign = Utils.TiltFromUpVector(sensors.closestGroundNormal);
                    Quaternion currentRot = Utils.TiltFromUpVector(sensors.upVector);
                    if (sensors.distanceToGround > alignToGroundEndDist) {
                        groundAlign = Quaternion.Lerp(currentRot, groundAlign, 8f * Time.fixedDeltaTime);
                    }
                    float t = Mathf.Clamp01((alignToGroundStartDist - sensors.distanceToGround) / (alignToGroundStartDist - alignToGroundEndDist));
                    moveForce.upRotation = Quaternion.Lerp(sensors.airBaseRotation, groundAlign, t);
                    moveForce.tiltStrength = Mathf.Clamp01(1f - 4f * t);

                    Debug.DrawLine(sensors.closestGroundPoint, sensors.closestGroundPoint + sensors.closestGroundNormal, Color.blue);
                }
                else
                {
                    // apply air move + tilt
                    moveForce.upRotation = sensors.airBaseRotation;
                    moveForce.tiltStrength = 1f;
                    moveForce.tiltAngle = moveForce.airTiltResponse * input.move * parameters.maxAirTilt ;

                    // Added to, not replacing, so a pull a tool added (the magnet) still applies.
                    moveForce.airMove += input.move * Vector3.forward * parameters.airMoveStrength * moveForce.airMoveResponse;
                    //float inputTiltAmount = 45f * Mathf.Clamp01(sensors.inAirTime - 0.5f);
                   // moveForce.tiltAngle = inputTiltAmount * input.move;

                   // moveForce.airMove = input.move * Vector3.forward * parameters.airMoveStrength;
                }
            } 
        }
    }

    // Wheels only hold and drive the creature when it stands on all of them. Landing at the tilt the
    // held input gave it, it stayed propped on two and lost its speed: the ground sensor missed the
    // floor, so the air rules kept tilting it. Here it follows its path a moment ahead and turns to
    // the surface it will meet, letting go of the input's tilt; the push from the input still applies.
    void AlignToLanding(KobotoMoveForce moveForce, KobotoSensor sensors) {
        if (!moveForce.alignToLanding || sensors.onGround || sensors.onCeiling) {
            return;
        }
        // A spring worn with the wheels lands on its coil and bounces, so it keeps the input's tilt.
        if (HasTool(EAttachmentType.Spring)) {
            return;
        }
        // Tools that fly by tilting keep their tilt, except a jetpack, which can land on wheels.
        if (moveForce.airForcesSet && (!HasTool(EAttachmentType.Jetpack) || HasTool(EAttachmentType.Propellor))) {
            return;
        }
        Vector3 normal;
        if (touchingGround) {
            normal = touchingGroundNormal;
        } else if (!PredictLanding(moveForce, out normal)) {
            // Held against a ceiling by its edge, it is not heading for it any more.
            if (!moveForce.alignToCeiling || !sensors.closeToCeiling
                || sensors.distanceToCeiling > parameters.alignToCeilingEndDist
                || !IsLandable(sensors.closestCeilingNormal, true)) {
                return;
            }
            normal = sensors.closestCeilingNormal;
        }
        moveForce.upRotation = Utils.TiltFromUpVector(normal.y < 0f ? -normal : normal);
        moveForce.tiltAngle = 0f;
        moveForce.tiltStrength = 1f;
        moveForce.tiltResponse = LandingTiltResponse;
        // Roll from the first touch: the body's grip took speed off at the moment of landing.
        moveForce.dynamicFriction = 0f;
        moveForce.staticFriction = 0f;
    }

    // The surface it will meet within the look-ahead time, following its fall.
    bool PredictLanding(KobotoMoveForce moveForce, out Vector3 normal) {
        const int steps = 4;
        normal = Vector3.up;
        int layers = LayerMask.GetMask("Default", "Koboto");
        Vector3 extents = activeCollider.bounds.extents;
        float radius = 0.9f * Mathf.Min(extents.y, extents.z);
        Vector3 position = Center;
        Vector3 velocity = rb.linearVelocity;
        Vector3 gravity = moveForce.useGravity ? Physics.gravity : Vector3.zero;
        float dt = parameters.landingLookAhead / steps;
        for (int i = 0; i < steps; i++) {
            Vector3 move = (velocity + 0.5f * dt * gravity) * dt;
            float distance = move.magnitude;
            RaycastHit hit;
            if (distance > 0.0001f
                && Physics.SphereCast(position, radius, move / distance, out hit, distance, layers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform)) {
                normal = hit.normal;
                // On an edge the sphere's normal is between the faces: take the face's own.
                RaycastHit face;
                if (hit.collider.Raycast(new Ray(hit.point + 0.2f * hit.normal, -hit.normal), out face, 0.4f)) {
                    normal = face.normal;
                }
                return IsLandable(normal, moveForce.alignToCeiling);
            }
            position += move;
            velocity += gravity * dt;
        }
        return false;
    }

    static bool IsLandable(Vector3 normal, bool ceilings) {
        float slope = Vector3.Angle(normal, Vector3.up);
        return slope <= MaxWalkableAngle || (ceilings && slope >= 180f - MaxWalkableAngle);
    }

    // A creature touching walkable ground but tilted well off it (landed on its side or edge) is not
    // "on the ground" to the sensors: the down probe points away from it, so the air rules apply, and
    // with a tool that tilts to the input (the spring) holding a direction kept it propped on its edge.
    // Here it turns to the ground's normal instead, ignoring the tilt input, until it is back on its
    // feet. The original held the creature's rotation with a very stiff joint, so it never stayed down.
    // In the air against a wall (the sensors can take a wall for a ceiling), holding towards it
    // pinned the creature there at its tilted angle; it now turns upright and slides down.
    // In a corner (touching walkable ground and a wall at once) the floor wins. The sensors and the
    // wheel probes can take the wall for ground, so the creature turned onto the wall until the
    // sensors lost the floor, then this righted it to the floor, over and over, and it stayed stuck.
    void RightIfToppled(KobotoMoveForce moveForce, KobotoSensor sensors) {
        if (touchingGround && touchingWall) {
            bool aimedAtWall = Mathf.Abs(Utils.AngleFromWorldUp(moveForce.upRotation)) > MaxWalkableAngle;
            bool offTheFloor = Vector3.Angle(kobotoTransform.up, touchingGroundNormal) >= ToppledAngle;
            if (!aimedAtWall && !offTheFloor) {
                return;
            }
            moveForce.upRotation = Utils.TiltFromUpVector(touchingGroundNormal);
            moveForce.tiltAngle = 0f;
            moveForce.tiltStrength = 0f;
            return;
        }
        if (sensors.onGround || (sensors.onCeiling && moveForce.alignToCeiling)) {
            return;
        }
        if (touchingGround) {
            if (Vector3.Angle(kobotoTransform.up, touchingGroundNormal) < ToppledAngle) {
                return;
            }
            moveForce.upRotation = Utils.TiltFromUpVector(touchingGroundNormal);
        } else if (touchingWall) {
            moveForce.upRotation = Quaternion.identity;
            moveForce.dynamicFriction = 0f;
            moveForce.staticFriction = 0f;
        } else {
            return;
        }
        moveForce.tiltAngle = 0f;
        moveForce.tiltStrength = 0f;
    }

    void OnCollisionEnter(Collision collision) {
        RecordGroundContacts(collision);
    }

    void OnCollisionStay(Collision collision) {
        RecordGroundContacts(collision);
    }

    void RecordGroundContacts(Collision collision) {
        if (rb == null) {
            return;
        }
        Vector3 centre = rb.worldCenterOfMass;
        for (int i = 0; i < collision.contactCount; i++) {
            ContactPoint contact = collision.GetContact(i);
            Vector3 n = contact.normal;
            // Make the normal point from the surface towards this creature.
            if (Vector3.Dot(n, centre - contact.point) < 0f) {
                n = -n;
            }
            float slope = Vector3.Angle(n, Vector3.up);
            if (slope > MaxWalkableAngle) {
                if (slope < 180f - MaxWalkableAngle) {
                    touchedWallThisStep = true;
                }
                continue;
            }
            // Keep the flattest ground touched.
            if (!touchedGroundThisStep || n.y > touchedGroundNormal.y) {
                touchedGroundNormal = n;
                touchedGroundThisStep = true;
            }
        }
    }

    public static void ApplyAirForces(KobotoMoveForce moveForce, InputData input, KobotoSensor sensors, KobotoParameters parameters) {
    }



    }
