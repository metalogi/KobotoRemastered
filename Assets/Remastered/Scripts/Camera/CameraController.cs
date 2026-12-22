using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraController : MonoBehaviour {

    public Camera mainCamera;
    Dictionary<string, KCam> cameras = new Dictionary<string, KCam>();
    List<KCam> camList = new List<KCam>();
    KCam activeCam;
    AudioListener audioListener;

    // The glide to another camera, while there is one. A new change takes over from it.
    Coroutine transition;
    KCam transitionTarget;
    // Where the glide has got to. Kept because the main camera is attached to the camera it is
    // leaving, which may be moved in the meantime.
    Vector3 viewPosition;
    Quaternion viewRotation;
    float viewFieldOfView;

    LevelZoneWorld worldZone;
    List<LevelZoneCameraForbidden> cameraForbiddenZones;

    void OnEnable() {
        audioListener = mainCamera.GetComponent<AudioListener> ();
    }


    public void RegisterCamera(string tag, KCam cam) {
      
        cameras.Add(tag, cam);
        camList.Add(cam);

        cam.camera.enabled = false;

        cam.SetActive(false);
    }

    public bool IsCamActive(string tag) {
        return activeCam == cameras[tag];
    }

    public void SwitchToCamera(string tag) {
        KCam toCam;
        if (!cameras.TryGetValue(tag, out toCam)) {
            return;
        }

        SwitchToKCam (toCam);
       
    }

    public void LerpToCamera(string tag, float time) {
        if (activeCam == null) {
            SwitchToCamera (tag);
            return;
        }

        KCam toCam;
        if (!cameras.TryGetValue(tag, out toCam)) {
            return;
        }

        mainCamera.enabled = true;
        GameManager.SetAudioListener (audioListener);


        StartLerp(toCam, time);
    }

    public void SwitchToKCam(KCam toCam) {

        StopLerp();

        activeCam = toCam;
        mainCamera.enabled = true;
        GameManager.SetAudioListener (audioListener);

        mainCamera.transform.SetParent(activeCam.transform, false);
        mainCamera.CopyFrom(activeCam.camera);
        foreach (KCam c in camList) {
            c.SetActive(c == activeCam);

        }

        if (!camList.Contains(toCam)) {
            camList.Add(toCam);
        }

    }

    public void LerpToKCam(KCam toCam, float time) {
        if (activeCam == null) {
            SwitchToKCam(toCam);
            return;
        }
        if (!camList.Contains(toCam)) {
            camList.Add(toCam);
        }
        mainCamera.enabled = true;
        StartLerp(toCam, time);
    }

    public void CopyPositionFromActive(KCam cam)
    {
        if (cam == activeCam || activeCam == null)
            return;

        cam.transform.position = activeCam.transform.position;
        cam.transform.rotation = activeCam.transform.rotation;
    }

    void StartLerp(KCam toCam, float time) {
        if (transitionTarget == toCam) {
            return; // already on the way
        }
        bool midway = transitionTarget != null;
        StopLerp();
        transitionTarget = toCam;
        transition = StartCoroutine(CameraLerp(activeCam, toCam, time, midway));
    }

    void StopLerp() {
        if (transitionTarget == null) {
            return;
        }
        StopCoroutine(transition);
        if (transitionTarget != activeCam) {
            transitionTarget.SetActive(false);
        }
        transitionTarget = null;
    }

    // Glides from fromCam, or if midway, from where the glide before had got to.
    IEnumerator CameraLerp(KCam fromCam, KCam toCam, float time, bool midway) {

        toCam.SetActive(true);

        Vector3 startPosition = viewPosition;
        Quaternion startRotation = viewRotation;
        float startFieldOfView = viewFieldOfView;

        float lerpTime = 0;
        while (lerpTime < time) {
            float t = lerpTime / time;
            if (!midway) {
                startPosition = fromCam.transform.position;
                startRotation = fromCam.transform.rotation;
                startFieldOfView = fromCam.camera.fieldOfView;
            }
            viewPosition = Vector3.Lerp(startPosition, toCam.transform.position, t);
            viewRotation = Quaternion.Lerp(startRotation, toCam.transform.rotation, t);
            viewFieldOfView = Mathf.Lerp(startFieldOfView, toCam.camera.fieldOfView, t);
            mainCamera.transform.position = viewPosition;
            mainCamera.transform.rotation = viewRotation;
            mainCamera.fieldOfView = viewFieldOfView;
            lerpTime += Time.deltaTime;
            yield return null;
        }

        mainCamera.transform.SetParent(toCam.transform, false);
        mainCamera.CopyFrom(toCam.camera);

        activeCam = toCam;
        if (fromCam != toCam) {
            fromCam.SetActive(false);
        }
        transitionTarget = null;
    }

    public void SetCameraForbiddenZones(LevelZoneWorld worldZone, List<LevelZoneCameraForbidden> zones)
    {
        this.worldZone = worldZone;
        cameraForbiddenZones = zones;
    }

    public void CheckLevelZones()
    {
        foreach (KCam cam in cameras.Values)
        {
            cam.inForbiddenZone = false;
            cam.forbiddenExit = cam.camera.transform.position;
            cam.forbiddenStrength = 0;
            cam.forbiddenDirection = Vector3.zero;

            if (cam.isActiveAndEnabled)
            {
                
                worldZone.UpdateCamera(cam);

                if (cam.inForbiddenZone)
                    continue;
                
                foreach (var zone in cameraForbiddenZones)
                {
                    zone.UpdateCamera(cam);
                    if (cam.inForbiddenZone)
                        continue;
                }
            }
        }
    }
        


}
