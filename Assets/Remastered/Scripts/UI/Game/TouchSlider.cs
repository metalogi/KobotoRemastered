using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Steering with a horizontal thumb slider at the bottom left of the HUD. The further the thumb is
// from the middle, the stronger the tilt; letting go stops. Read by InputModuleSwipe.
public class TouchSlider : TouchControl, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler {

    // HUD units (the canvas is 2208 wide).
    static readonly Vector2 touchArea = new Vector2(640f, 230f);
    static readonly Vector2 position = new Vector2(40f, 115f); // clears the pause button in the corner
    const float trackHeight = 60f;
    const float knobSize = 140f;
    const float travel = 230f; // from the middle to either end
    const float deadZone = 0.08f;
    const int noPointer = int.MinValue;

    static TouchSlider instance;

    RectTransform knob;
    Image track;
    int pointerId = noPointer;
    float value;

    protected override ETouchStyle Style {
        get { return ETouchStyle.Slider; }
    }

    // -1 (left end) to 1 (right end).
    public static float Value {
        get { return instance != null && instance.Visible ? instance.value : 0f; }
    }

    public override void Awake() {
        base.Awake();
        instance = this;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = touchArea;

        track = AddShape(transform, "Track", HudShapes.Circle, new Vector2(2f * travel + trackHeight, trackHeight), new Color(0f, 0f, 0f, 0.35f));
        track.type = Image.Type.Sliced; // a pill: the circle's halves stay round and the middle stretches
        AddShape(transform, "Middle", HudShapes.Circle, new Vector2(14f, 14f), new Color(1f, 1f, 1f, 0.6f));
        knob = AddShape(transform, "Knob", HudShapes.Circle, new Vector2(knobSize, knobSize), new Color(1f, 1f, 1f, 0.8f)).rectTransform;
        Refresh();
    }

    void OnDestroy() {
        if (instance == this) instance = null;
    }

    protected override void Refresh() {
        base.Refresh();
        // Sizes the pill's round ends. Not in Awake: the canvas may not have its scale settings yet.
        if (Visible) track.pixelsPerUnitMultiplier = 128f / trackHeight * track.canvas.referencePixelsPerUnit / 100f;
    }

    void IInitializePotentialDragHandler.OnInitializePotentialDrag(PointerEventData eventData) {
        eventData.useDragThreshold = false;
    }

    void IPointerDownHandler.OnPointerDown(PointerEventData eventData) {
        if (pointerId != noPointer) return; // a second finger does not take over
        pointerId = eventData.pointerId;
        Follow(eventData);
    }

    void IDragHandler.OnDrag(PointerEventData eventData) {
        if (eventData.pointerId == pointerId) Follow(eventData);
    }

    void IPointerUpHandler.OnPointerUp(PointerEventData eventData) {
        if (eventData.pointerId == pointerId) Release();
    }

    void Follow(PointerEventData eventData) {
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out local)) return;
        SetKnob(Mathf.Clamp((local.x - rect.rect.center.x) / travel, -1f, 1f));
    }

    protected override void Release() {
        pointerId = noPointer;
        SetKnob(0f);
    }

    void SetKnob(float t) {
        // Starts from zero at the edge of the dead zone, so there is no jump there.
        value = Mathf.Sign(t) * Mathf.InverseLerp(deadZone, 1f, Mathf.Abs(t));
        if (knob != null) knob.anchoredPosition = new Vector2(t * travel, 0f);
    }
}
