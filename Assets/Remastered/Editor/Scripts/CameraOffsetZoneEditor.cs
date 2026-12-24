using UnityEditor;
using UnityEngine;

// The original's CameraOffsetZone is still on the converted levels' objects, with the original's
// values, but does nothing: the zone that works is the LevelZoneCameraModifier on its CamZone child.
// So its fields are greyed out, and it points to that zone.
[CustomEditor(typeof(Kubrik.Legacy.CameraOffsetZone))]
public class CameraOffsetZoneEditor : Editor {

    public override void OnInspectorGUI() {
        var zone = ((Component)target).GetComponentInChildren<LevelZoneCameraModifier>(true);
        EditorGUILayout.HelpBox("The original game's values, in its units (10 to a metre). They do nothing here. "
            + (zone != null ? "The camera uses the offset on " + zone.name + "." : "This one has no working zone of its own."), MessageType.Info);
        if (zone != null && GUILayout.Button("Select " + zone.name)) Selection.activeObject = zone.gameObject;
        using (new EditorGUI.DisabledScope(true)) DrawDefaultInspector();
    }
}
