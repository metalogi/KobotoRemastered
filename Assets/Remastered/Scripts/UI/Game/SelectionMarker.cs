using UnityEngine;
using UnityEngine.UI;

// A yellow arrow bobbing above the selected creature, on levels where there is a choice. Made by UIGame.
public class SelectionMarker : KobotoMono {

    // HUD units (the canvas is 2208 wide).
    static readonly Vector2 arrowSize = new Vector2(90f, 80f); // before it is turned to point down
    static readonly Vector2 shadowOffset = new Vector2(3f, -5f);
    const float gap = 34f;
    const float bob = 12f;
    const float bobsPerSecond = 1.2f;
    const float headRoom = 1.7f; // the top of a creature wearing a tool, in creature radiuses

    // The same as PushArrow.
    static readonly Color arrowColor = new Color(1f, 0.85f, 0.29f);
    static readonly Color shadowColor = new Color(0.66f, 0.47f, 0.1f);

    UIGame hud;
    RectTransform rect;
    CanvasGroup group;

    // The creature being pointed out, or null.
    public Koboto Target { get; private set; }

    // Behind the HUD's buttons.
    public static SelectionMarker Create(UIGame hud) {
        var obj = new GameObject("SelectionMarker", typeof(RectTransform));
        obj.layer = hud.gameObject.layer;
        obj.transform.SetParent(hud.transform, false);
        obj.transform.SetAsFirstSibling();
        var marker = obj.AddComponent<SelectionMarker>();
        marker.hud = hud;
        return marker;
    }

    public override void Awake() {
        base.Awake();
        rect = (RectTransform)transform;
        rect.sizeDelta = Vector2.zero;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
        AddArrow("Shadow", shadowColor, shadowOffset);
        AddArrow("Arrow", arrowColor, Vector2.zero);
    }

    void AddArrow(string shapeName, Color color, Vector2 position) {
        var obj = new GameObject(shapeName, typeof(RectTransform));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(transform, false);
        var image = obj.AddComponent<Image>();
        image.sprite = HudShapes.Arrow;
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = arrowSize;
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
    }

    // After the camera and the creatures have moved.
    void LateUpdate() {
        Vector2 centre = Vector2.zero;
        float radius = 0f;
        Koboto selected = currentGameState == EGameState.Play ? Choice() : null;
        Target = selected != null && hud.Locate(selected, out centre, out radius) ? selected : null;
        group.alpha = Target != null ? 1f : 0f;
        if (Target == null) return;
        float above = radius * headRoom + gap + arrowSize.x * 0.5f
            + bob * Mathf.Sin(Time.time * bobsPerSecond * 2f * Mathf.PI);
        float highest = ((RectTransform)hud.transform).rect.height * 0.5f - arrowSize.x * 0.5f;
        rect.anchoredPosition = new Vector2(centre.x, Mathf.Min(centre.y + above, highest));
    }

    // The selected creature, if there is another one to choose.
    static Koboto Choice() {
        Level level = GameManager.Instance != null ? GameManager.Instance.currentLevel : null;
        if (level == null || level.kobotos == null) return null;
        int alive = 0;
        foreach (Koboto koboto in level.kobotos) {
            if (koboto != null && koboto.currentState == KobotoState.Alive) alive++;
        }
        return alive > 1 ? level.GetSelectedKoboto() : null;
    }
}
