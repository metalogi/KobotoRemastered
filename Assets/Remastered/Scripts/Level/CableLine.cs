using UnityEngine;
using UnityEngine.SceneManagement;
using L = Kubrik.Legacy;

// A cable drawn as a line between two points, such as those holding up level 13's balloon platforms:
// port of the original cable.js. An end can hang from another object, keeping its distance from it.
// The line's points saved in the scenes are at the original's scale, so they must be set again.
[RequireComponent(typeof(LineRenderer))]
public class CableLine : MonoBehaviour {

    public Transform start;
    public Transform end;
    public Transform startObject;
    public Transform endObject;

    LineRenderer line;
    Vector3 startOffset, endOffset;

    // Sets up a scene's original cables; their old scripts only hold data now.
    public static void StartCables(Scene scene) {
        foreach (GameObject root in scene.GetRootGameObjects()) {
            foreach (var old in root.GetComponentsInChildren<L.cable>(true)) {
                if (old.start == null || old.end == null || old.GetComponent<LineRenderer>() == null
                    || old.GetComponent<CableLine>() != null) continue;
                var cable = old.gameObject.AddComponent<CableLine>();
                cable.start = old.start;
                cable.end = old.end;
                if (!old.autoUpdate) continue; // the ends stay where they are on their parent
                cable.startObject = old.StartObject;
                cable.endObject = old.EndObject;
            }
        }
    }

    void Start() {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        if (startObject != null) startOffset = start.position - startObject.position;
        if (endObject != null) endOffset = end.position - endObject.position;
        SetEnds();
    }

    void LateUpdate() {
        SetEnds();
    }

    void SetEnds() {
        if (startObject != null) start.position = startObject.position + startOffset;
        if (endObject != null) end.position = endObject.position + endOffset;
        line.SetPosition(0, start.position);
        line.SetPosition(1, end.position);
    }
}
