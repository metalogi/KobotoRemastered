using UnityEngine;

// A copy of a tool that flies from its button to the creature as it is fitted, as in the original
// (SwapAnimScreenSpace in UIEditor.js).
public class ToolFlight : MonoBehaviour {

    public const float FlightTime = 0.2f;

    Camera cam;
    Transform target;
    Vector3 from; // pixels, and metres from the camera
    float time;

    // model is the tool's visible part, already on the creature. buttonSize is in pixels; the copy
    // starts at about that size.
    public static void Launch(MeshRenderer model, Camera cam, Vector2 button, float buttonSize) {
        if (buttonSize <= 0f) return;

        var copy = new GameObject(model.name + " flying");
        copy.layer = model.gameObject.layer;
        copy.transform.localScale = model.transform.lossyScale;
        copy.AddComponent<MeshFilter>().sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
        var copyRenderer = copy.AddComponent<MeshRenderer>();
        copyRenderer.sharedMaterials = model.sharedMaterials;
        copyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        float pixelsPerMetre = cam.pixelHeight / (2f * Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad)); // 1 m away
        float distance = model.bounds.size.y * pixelsPerMetre / buttonSize;
        distance = Mathf.Max(distance, cam.nearClipPlane + model.bounds.extents.magnitude);

        var flight = copy.AddComponent<ToolFlight>();
        flight.cam = cam;
        flight.target = model.transform;
        flight.from = new Vector3(button.x, button.y, distance);
        flight.Place();
    }

    // Late, so that the camera and the creature have moved for this frame.
    void LateUpdate() {
        time += Time.deltaTime;
        if (time >= FlightTime || target == null || cam == null) {
            Destroy(gameObject);
            return;
        }
        Place();
    }

    void Place() {
        Vector3 to = cam.WorldToScreenPoint(target.position);
        transform.position = cam.ScreenToWorldPoint(Vector3.Lerp(from, to, time / FlightTime));
        transform.rotation = target.rotation;
    }
}
