using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// Base for steering by holding a thumb on the left or right of the screen, which forces
// the creatures that way. The subclasses differ only in how they show it: HoldControls pushes with
// arrows, MagnetControls pulls with magnets. Read by InputModuleHold.
public abstract class SideControls : TouchControl, ICanvasRaycastFilter, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler {

    const float creatureRadius = 0.7f; // metres

    static readonly List<SideControls> all = new List<SideControls>();

    struct Finger {
        public int id;
        public float side;
    }

    // In the order they went down; the last one steers, so rolling from one thumb to the other works.
    readonly List<Finger> fingers = new List<Finger>();

    // -1 while the left is held, 1 for the right, otherwise 0.
    public static float Direction {
        get {
            foreach (SideControls controls in all) {
                if (controls.Visible) return controls.HeldSide;
            }
            return 0f;
        }
    }

    // How much of the screen's width, in the middle, does not steer.
    protected virtual float DeadWidth {
        get { return 0f; }
    }

    protected float HeldSide {
        get { return fingers.Count > 0 ? fingers[fingers.Count - 1].side : 0f; }
    }

    public override void Awake() {
        base.Awake();
        all.Add(this);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    protected virtual void OnDestroy() {
        all.Remove(this);
    }

    protected override void Release() {
        fingers.Clear();
    }

    // Where a creature that the input moves is on the HUD, from the middle of the screen, and about how
    // wide it is from its middle. False if there is nothing to show.
    protected bool Locate(Koboto koboto, out Vector2 centre, out float radius) {
        centre = Vector2.zero;
        radius = 0f;
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        Camera cam = level != null && level.cameraController != null ? level.cameraController.mainCamera : null;
        if (cam == null || koboto == null || koboto.currentState != KobotoState.Alive) return false;

        Vector3 middle = cam.WorldToScreenPoint(koboto.Center);
        if (middle.z <= 0f) return false;
        Vector3 side = cam.WorldToScreenPoint(koboto.Center + cam.transform.right * creatureRadius);
        Vector2 edge;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, middle, null, out centre);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, side, null, out edge);
        radius = Mathf.Abs(edge.x - centre.x);
        return true;
    }

    // The level's creatures, or null.
    protected static List<Koboto> Creatures {
        get {
            Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
            return level != null ? level.kobotos : null;
        }
    }

    void IInitializePotentialDragHandler.OnInitializePotentialDrag(PointerEventData eventData) {
        eventData.useDragThreshold = false;
    }

    // Presses in the middle go to whatever is behind, if anything.
    bool ICanvasRaycastFilter.IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) {
        return Side(screenPoint) != 0f;
    }

    void IPointerDownHandler.OnPointerDown(PointerEventData eventData) {
        fingers.RemoveAll(f => f.id == eventData.pointerId);
        float side = Side(eventData.position);
        if (side != 0f) fingers.Add(new Finger { id = eventData.pointerId, side = side });
        Refresh();
    }

    // Sliding across the middle changes direction, on reaching the other side.
    void IDragHandler.OnDrag(PointerEventData eventData) {
        int i = fingers.FindIndex(f => f.id == eventData.pointerId);
        float side = Side(eventData.position);
        if (i >= 0 && side != 0f) fingers[i] = new Finger { id = eventData.pointerId, side = side };
    }

    void IPointerUpHandler.OnPointerUp(PointerEventData eventData) {
        fingers.RemoveAll(f => f.id == eventData.pointerId);
        Refresh();
    }

    // 0 in the middle.
    float Side(Vector2 position) {
        float x = position.x / Screen.width - 0.5f;
        if (Mathf.Abs(x) < DeadWidth * 0.5f) return 0f;
        return x < 0f ? -1f : 1f;
    }
}
