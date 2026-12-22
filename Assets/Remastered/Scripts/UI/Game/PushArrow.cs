using UnityEngine;
using UnityEngine.UI;

// The arrow behind a creature that shows which way it is being pushed (HoldControls). It nudges
// towards the creature with speed lines behind it, and is bigger for a stronger push.
public class PushArrow : MonoBehaviour {

    // HUD units (the canvas is 2208 wide).
    static readonly Vector2 arrowSize = new Vector2(213f, 190f);
    static readonly Vector2 shadowOffset = new Vector2(6f, -9f);
    static readonly Color arrowColor = new Color(1f, 0.85f, 0.29f);
    static readonly Color shadowColor = new Color(0.66f, 0.47f, 0.1f);
    const float gap = 20f;
    const float nudge = 26f;
    const float nudgesPerSecond = 2f;

    RectTransform rect;
    RectTransform shadow;
    readonly Image[] lines = new Image[3];

    public static PushArrow Create(Transform parent) {
        var obj = new GameObject("PushArrow", typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        return obj.AddComponent<PushArrow>();
    }

    void Awake() {
        rect = (RectTransform)transform;
        shadow = Add("Shadow", HudShapes.Arrow, arrowSize, shadowColor, shadowOffset).rectTransform;
        Add("Arrow", HudShapes.Arrow, arrowSize, arrowColor, Vector2.zero);
        for (int i = 0; i < lines.Length; i++) {
            bool middle = i == 1;
            lines[i] = Add("Line", HudShapes.Line, new Vector2(middle ? 110f : 65f, 10f), arrowColor,
                new Vector2(-arrowSize.x * 0.5f - 65f, (i - 1) * 37f));
        }
    }

    Image Add(string shapeName, Sprite sprite, Vector2 size, Color color, Vector2 position) {
        var obj = new GameObject(shapeName, typeof(RectTransform));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(transform, false);
        var image = obj.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        return image;
    }

    // Moves behind the creature.
    public void Follow(Vector2 creature, float creatureRadius, float direction) {
        // The levels' usual push (0.5) is the normal size.
        float size = Mathf.Lerp(0.7f, 1.3f, TouchSettings.Strength);
        float phase = Mathf.Repeat(Time.time * nudgesPerSecond, 1f);
        float back = nudge * (1f - phase) * (1f - phase);
        float distance = creatureRadius + gap + (arrowSize.x * 0.5f + back) * size;

        rect.anchoredPosition = creature - new Vector2(direction * distance, 0f);
        rect.localScale = new Vector3(direction * size, size, 1f);
        // The shadow falls the same way whichever way the arrow points.
        shadow.anchoredPosition = new Vector2(direction * shadowOffset.x, shadowOffset.y);
        foreach (Image line in lines) {
            line.color = new Color(arrowColor.r, arrowColor.g, arrowColor.b, 0.8f * (1f - phase));
        }
    }
}
