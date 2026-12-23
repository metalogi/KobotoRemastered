using UnityEngine;
using UnityEngine.UI;

// Points out the wheels button to a player who keeps pushing a creature that has nothing to move with:
// the button pulses about its middle and a yellow arrow points to it. Shows once the push has been held
// for a while, and stays a moment after it stops, to leave time to reach the button. The level says
// whether it is wanted (Level.ShowsWheelHint). Made by UIGame.
public class WheelHint : KobotoMono {

    // Seconds of pushing before the hint shows, and that it stays after the push stops.
    public const float HoldTime = 1f;
    public const float LingerTime = 1.5f;

    const float fadeTime = 0.2f;
    const float pulsesPerSecond = 1.5f;
    const float pulseSize = 0.2f;

    // Relative to the button's size.
    static readonly Vector2 arrowSize = new Vector2(0.8f, 0.71f);
    static readonly Vector2 shadowOffset = new Vector2(0.025f, -0.035f);
    const float gap = 0.12f; // from the button at its biggest
    const float nudge = 0.15f;

    // The same as PushArrow.
    static readonly Color arrowColor = new Color(1f, 0.85f, 0.29f);
    static readonly Color shadowColor = new Color(0.66f, 0.47f, 0.1f);

    UIGame hud;
    CanvasGroup group;
    RectTransform rect, arrow, shadow;

    Koboto creature;
    UIAttachmentButton target;
    float held, linger, shown, phase;

    // The button being pointed out, or null.
    public UIAttachmentButton Target {
        get { return target; }
    }

    // buttons is the tool buttons' parent; the hint sits among them, outside their layout.
    public static WheelHint Create(UIGame hud, RectTransform buttons) {
        var obj = new GameObject("WheelHint", typeof(RectTransform));
        obj.layer = buttons.gameObject.layer;
        obj.transform.SetParent(buttons, false);
        obj.AddComponent<LayoutElement>().ignoreLayout = true;
        var hint = obj.AddComponent<WheelHint>();
        hint.hud = hud;
        return hint;
    }

    public override void Awake() {
        base.Awake();
        rect = (RectTransform)transform;
        rect.sizeDelta = Vector2.zero;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
        shadow = AddArrow("Shadow", shadowColor);
        arrow = AddArrow("Arrow", arrowColor);
    }

    RectTransform AddArrow(string shapeName, Color color) {
        var obj = new GameObject(shapeName, typeof(RectTransform));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(transform, false);
        var image = obj.AddComponent<Image>();
        image.sprite = HudShapes.Arrow;
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    // Takes the hint away at once; the push must be held again for it to come back.
    public void Clear() {
        held = linger = shown = phase = 0f;
        if (target != null) target.transform.localScale = Vector3.one;
        target = null;
        group.alpha = 0f;
    }

    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        Clear();
    }

    // After the buttons have been laid out.
    void LateUpdate() {
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        // The tool buttons only work on the selected creature.
        Koboto selected = level != null ? level.GetSelectedKoboto() : null;
        if (currentGameState != EGameState.Play || selected == null || selected != creature || !level.ShowsWheelHint) {
            Clear();
            creature = selected;
            return;
        }

        if (selected.PushedInPlace) {
            held += Time.deltaTime;
            if (held >= HoldTime) linger = LingerTime;
        } else {
            held = 0f;
            linger -= Time.deltaTime;
        }

        bool show = linger > 0f;
        if (show && target == null) {
            target = hud.WheelsButton();
            phase = 0f;
        }
        if (target == null) return;

        shown = Mathf.MoveTowards(shown, show ? 1f : 0f, Time.deltaTime / fadeTime);
        if (shown <= 0f && !show) {
            Clear();
            return;
        }
        phase += Time.deltaTime * pulsesPerSecond;
        // 0 at rest, 1 at its biggest.
        float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
        target.transform.localScale = Vector3.one * (1f + pulseSize * pulse * shown);
        Point(pulse);
    }

    // Left of the button, moving towards it as it grows.
    void Point(float pulse) {
        var button = (RectTransform)target.transform;
        float size = button.rect.height;
        float tip = 0.5f * (1f + pulseSize) + gap + nudge * (1f - pulse);
        rect.position = button.position;
        arrow.sizeDelta = shadow.sizeDelta = arrowSize * size;
        arrow.anchoredPosition = new Vector2(-(tip + 0.5f * arrowSize.x) * size, 0f);
        shadow.anchoredPosition = arrow.anchoredPosition + shadowOffset * size;
        group.alpha = shown;
    }
}
