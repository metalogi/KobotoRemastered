using UnityEngine;
using UnityEngine.UI;

// Base for the on-screen steering controls (HoldControls, MagnetControls, TouchSlider). UIGame creates them all; the
// one for the chosen touch style shows during play once the player has touched the screen (from the
// start on phones), and hides again when they press a key.
public abstract class TouchControl : KobotoMono {

    CanvasGroup canvasGroup;

    protected RectTransform rect;

    // True once the screen has been touched, until a key is pressed.
    public static bool UsingTouch { get; private set; }

    public bool Visible { get; private set; }

    protected abstract ETouchStyle Style { get; }

    // Lets go of any finger.
    protected abstract void Release();

    public static T Create<T>(RectTransform hud) where T : TouchControl {
        var obj = new GameObject(typeof(T).Name, typeof(RectTransform));
        obj.layer = hud.gameObject.layer;
        obj.transform.SetParent(hud, false);
        obj.transform.SetAsFirstSibling(); // the HUD's buttons stay on top
        return obj.AddComponent<T>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResetUsingTouch() {
        UsingTouch = Application.isMobilePlatform;
    }

    public override void Awake() {
        base.Awake();
        rect = (RectTransform)transform;
        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        gameObject.AddComponent<Image>().color = Color.clear; // catches touches
    }

    public override void OnDisable() {
        base.OnDisable();
        Release();
    }

    void OnApplicationFocus(bool focused) {
        if (!focused) Release();
    }

    protected virtual void Update() {
        if (Input.touchCount > 0) {
            UsingTouch = true;
        } else if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2)) {
            UsingTouch = false;
        }
        Refresh();
    }

    // Shows the control as if the screen had been touched (used by tests).
    public void ShowForTouch() {
        UsingTouch = true;
        Refresh();
    }

    // At once, so nothing steers in the frame that play stops.
    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        Refresh();
    }

    // Hiding (dying, winning, restarting, pausing, the map, the settings screen) lets go of any finger,
    // so one still down afterwards does not steer until it is pressed again.
    protected virtual void Refresh() {
        bool wasVisible = Visible;
        Visible = UsingTouch && currentGameState == EGameState.Play && !SettingsScreen.IsOpen
            && TouchSettings.Style == Style;
        if (wasVisible && !Visible) Release();
        canvasGroup.alpha = Visible ? 1f : 0f;
        canvasGroup.interactable = Visible;
        canvasGroup.blocksRaycasts = Visible;
    }

    // A picture inside the control, which touches pass through.
    protected static Image AddShape(Transform parent, string shapeName, Sprite sprite, Vector2 size, Color color) {
        var obj = new GameObject(shapeName, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        var rt = (RectTransform)obj.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        var image = obj.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
