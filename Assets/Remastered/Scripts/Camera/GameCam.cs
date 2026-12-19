using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameCam : KCam {

    public Transform target;
    public int stackSize = 20;
    public float aimYOffset = 0.1f;
    public float baseOutDist = 10f;
    public float baseTilt = 11f;

    public float speedOutDistMultilpier = 1f;
    public float maxOutDist = 20f;
    public float zoomOutSpeed = 4f;
    public float zoomInSpeed =1f;
    // The remaster tilted the camera up when the creature was near a ceiling.
    // The original never did, and from the original's distance the tilt hides the floor.
    public bool tiltUnderCeilings = false;

    // Framing several creatures (the original's values, in metres).
    public float spreadOutDistMultiplier = 0.6f;
    public float splitDistance = 45f;
    public float splitHeight = 17f;
    public float rejoinDistance = 30f;
    public float rejoinHeight = 16f;
    bool framingAll = true;
    bool framingSeveral;   // framingAll with two or more live creatures
    float fastestSpeed;

   

    float outDist;
    float targetOutDist;
    float tilt;

    bool triggerReset;


    Vector3 baseOutVector;

    Koboto targetK;

    PStack posStack;

    Vector3 startPos;

	// Use this for initialization
	void Start () {
        startPos = transform.position;
        Koboto.Events.AddListener(KEventEnum.Selected, OnKobotoSelected);
        posStack = new PStack(stackSize);
        outDist = baseOutDist;
        targetOutDist = baseOutDist;
        baseOutVector = Quaternion.Euler(baseTilt, 270f, 0) * Vector3.forward;
    }

    public void SetTarget(Transform t) {
        posStack.SetAll(t.position);
        target = t;
    }

    void OnKobotoSelected(Koboto koboto) {
        targetK = koboto;
        target = koboto.transform;
        // While framing several creatures the aim doesn't depend on which one is selected.
        if (!framingSeveral) posStack.SetAll(target.position + aimYOffset * Vector3.up);
  

    }
	
	// Update is called once per frame
	void FixedUpdate () {
        
        if (currentGameState != EGameState.Play)
        {
            return;
        }
        if (target != null) {

          
            Vector3 targetPos;
            float pushOut = 0;
            float targetTilt = 0;
            float spread;

            targetK.GetCameraInfo(out targetPos, out pushOut, out targetTilt);
            if (!tiltUnderCeilings) targetTilt = 0;
            FrameLiveCreatures(ref targetPos, ref pushOut, out spread);

            if (triggerReset)
            {
                tilt = 0;
                targetOutDist = baseOutDist;
                outDist = targetOutDist;
                transform.position = targetPos - baseOutVector * outDist;
                transform.LookAt(targetPos);
                posStack.SetAll(targetPos + aimYOffset * Vector3.up);
                triggerReset = false;
            } 
            else
            {
                float targetSpeed = framingAll ? fastestSpeed : targetK.GetSpeed();

                posStack.Record(targetPos + aimYOffset * Vector3.up);
                Vector3 aimAt = posStack.Read();
                targetOutDist = Mathf.Min(maxOutDist, baseOutDist + spreadOutDistMultiplier * spread + targetSpeed * speedOutDistMultilpier) + pushOut;

                if (targetOutDist > outDist)
                {
                    outDist = Mathf.Lerp(outDist, targetOutDist, zoomOutSpeed * Time.fixedDeltaTime);
                }
                else
                {
                    outDist = Mathf.Lerp(outDist, targetOutDist, zoomInSpeed * Time.fixedDeltaTime);
                }

                float snap = 12f;
                float rotateSnap = 12f;
                float tiltSnap = 4f;
                tilt = Mathf.Lerp(tilt, targetTilt, tiltSnap * Time.fixedDeltaTime);


                Vector3 camOut = Quaternion.AngleAxis(tilt, Vector3.forward) * baseOutVector;
                Vector3 moveTo = aimAt - camOut * outDist;

                if (inForbiddenZone)
                {
                    moveTo = Vector3.Lerp(moveTo, forbiddenExit, forbiddenStrength);
                }

                transform.position = Vector3.Lerp(transform.position, moveTo, snap * Time.fixedDeltaTime);
                Quaternion rotateTo = Quaternion.LookRotation(aimAt - transform.position);

                transform.rotation = Quaternion.Lerp(transform.rotation, rotateTo, rotateSnap * Time.fixedDeltaTime);
                transform.LookAt(aimAt, Vector3.up);
            }
        }
	}

    public void Reset()
    {
        triggerReset = true;
        framingAll = true;
    }

    // As in the original (CameraManager.GetFocusInfo and GameCam): with more than one live creature
    // the camera aims at the middle of them and pulls back by 0.6 of their spread. When they get too
    // far apart it follows the selected creature alone, until they come back together.
    void FrameLiveCreatures(ref Vector3 focus, ref float pushOut, out float spread)
    {
        spread = 0f;
        fastestSpeed = 0f;
        framingSeveral = false;
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        if (level == null || level.kobotos == null) return;

        Vector3 sum = Vector3.zero, min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        float maxPushOut = 0f;
        int count = 0;
        foreach (Koboto k in level.kobotos)
        {
            if (k == null || k.currentState != KobotoState.Alive) continue;
            Vector3 p; float push, kTilt;
            k.GetCameraInfo(out p, out push, out kTilt);
            sum += p;
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
            maxPushOut = Mathf.Max(maxPushOut, push);
            fastestSpeed = Mathf.Max(fastestSpeed, k.GetSpeed());
            count++;
        }
        if (count == 1) focus = sum;   // the one still out there, even if a rescued creature is selected
        if (count < 2) { framingAll = true; return; }

        float across = Mathf.Max(max.z - min.z, max.y - min.y);
        float ySep = max.y - min.y;
        if (framingAll && (across > splitDistance || ySep > splitHeight)) framingAll = false;
        else if (!framingAll && across < rejoinDistance && ySep < rejoinHeight) framingAll = true;
        if (!framingAll) return;

        framingSeveral = true;
        focus = sum / count;
        pushOut = maxPushOut;
        spread = across;
    }

}

public class PStack {//class for averageing out position info over n frames

    Vector3[] values;
    int size;

    public PStack(int n) {
        values = new Vector3[n];
        size = n;
    }

    public void Record(Vector3 p) {
        for(int i=0; i<(size-1); i++)
        {
            values[i] = values[i+1];
        }
        values[size-1] = p;
    }

    public Vector3 Read() {
        Vector3 av = Vector3.zero;
        for(int i=0; i<size; i++) {
            av += values[i]/size;
        }
        return av;
    }

    public void SetAll(Vector3 p) {
        for(int i=0; i<size; i++) {
            values[i] = p;
        }
    }
}
