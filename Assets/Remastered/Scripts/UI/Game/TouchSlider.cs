using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The on-screen movement control: a horizontal thumb slider at the bottom left of the HUD. The
// further the thumb is from the middle, the stronger the tilt; letting go stops. UIGame creates it
// and InputModuleSwipe reads it. It shows during play once the player has touched the screen (from
// the start on phones), and hides again when they press a key.
public class TouchSlider : KobotoMono, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler {

    // HUD units (the canvas is 2208 wide).
    static readonly Vector2 touchArea = new Vector2(640f, 230f);
    static readonly Vector2 position = new Vector2(40f, 115f); // clears the pause button in the corner
    const float trackHeight = 60f;
    const float knobSize = 140f;
    const float travel = 230f; // from the middle to full tilt
    const float deadZone = 0.08f;
    const int noPointer = int.MinValue;

    static TouchSlider instance;

    CanvasGroup canvasGroup;
    RectTransform rect;
    RectTransform knob;
    Image track;
    Texture2D circle;
    Sprite sprite;
    bool usingTouch;
    int pointerId = noPointer;
    float value;

    // -1 (full tilt left) to 1 (full tilt right).
    public static float Value {
        get { return instance != null && instance.Visible ? instance.value : 0f; }
    }

    public bool Visible { get; private set; }

    public static TouchSlider Create(RectTransform hud) {
        var obj = new GameObject("TouchSlider", typeof(RectTransform));
        obj.layer = hud.gameObject.layer;
        obj.transform.SetParent(hud, false);
        obj.transform.SetAsFirstSibling(); // the HUD's buttons stay on top
        return obj.AddComponent<TouchSlider>();
    }

    public override void Awake() {
        base.Awake();
        instance = this;
        usingTouch = Application.isMobilePlatform;

        rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = touchArea;

        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        gameObject.AddComponent<Image>().color = Color.clear; // catches touches around the track

        circle = MakeCircle(128);
        sprite = Sprite.Create(circle, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(63f, 63f, 63f, 63f));
        track = AddShape("Track", new Vector2(2f * travel + trackHeight, trackHeight), new Color(0f, 0f, 0f, 0.35f));
        track.type = Image.Type.Sliced; // a pill: the circle's halves stay round and the middle stretches
        AddShape("Middle", new Vector2(14f, 14f), new Color(1f, 1f, 1f, 0.6f));
        knob = AddShape("Knob", new Vector2(knobSize, knobSize), new Color(1f, 1f, 1f, 0.8f)).rectTransform;

        Refresh();
    }

    void OnDestroy() {
        if (instance == this) instance = null;
        Destroy(sprite);
        Destroy(circle);
    }

    public override void OnDisable() {
        base.OnDisable();
        Release();
    }

    void OnApplicationFocus(bool focused) {
        if (!focused) Release();
    }

    void Update() {
        if (Input.touchCount > 0) {
            usingTouch = true;
        } else if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2)) {
            usingTouch = false;
        }
        Refresh();
    }

    // Shows the slider as if the screen had been touched (used by tests).
    public void ShowForTouch() {
        usingTouch = true;
        Refresh();
    }

    // Hiding keeps hold of the thumb, so one held down while the level restarts carries on steering
    // when play starts again.
    void Refresh() {
        InputManager input = InputManager.Instance;
        Visible = usingTouch && currentGameState == EGameState.Play
            && input != null && input.IsInputTypeEnabled(EInputType.Swipe);
        // Sizes the pill's round ends. Not in Awake: the canvas may not have its scale settings yet.
        if (Visible) track.pixelsPerUnitMultiplier = 128f / trackHeight * track.canvas.referencePixelsPerUnit / 100f;
        canvasGroup.alpha = Visible ? 1f : 0f;
        canvasGroup.interactable = Visible;
        canvasGroup.blocksRaycasts = Visible;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) {
        eventData.useDragThreshold = false;
    }

    public void OnPointerDown(PointerEventData eventData) {
        if (pointerId != noPointer) return; // a second finger does not take over
        pointerId = eventData.pointerId;
        Follow(eventData);
    }

    void IDragHandler.OnDrag(PointerEventData eventData) {
        if (eventData.pointerId == pointerId) Follow(eventData);
    }

    public void OnPointerUp(PointerEventData eventData) {
        if (eventData.pointerId == pointerId) Release();
    }

    void Follow(PointerEventData eventData) {
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out local)) return;
        SetKnob(Mathf.Clamp((local.x - rect.rect.center.x) / travel, -1f, 1f));
    }

    void Release() {
        pointerId = noPointer;
        SetKnob(0f);
    }

    void SetKnob(float t) {
        // Starts from zero at the edge of the dead zone, so there is no jump there.
        value = Mathf.Sign(t) * Mathf.InverseLerp(deadZone, 1f, Mathf.Abs(t));
        if (knob != null) knob.anchoredPosition = new Vector2(t * travel, 0f);
    }

    Image AddShape(string shapeName, Vector2 size, Color color) {
        var obj = new GameObject(shapeName, typeof(RectTransform));
        obj.layer = gameObject.layer;
        var rt = (RectTransform)obj.transform;
        rt.SetParent(transform, false);
        rt.sizeDelta = size;
        var image = obj.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Texture2D MakeCircle(int size) {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        float middle = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                float distance = new Vector2(x - middle, y - middle).magnitude;
                byte alpha = (byte)(255f * Mathf.Clamp01(size * 0.5f - distance));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}
