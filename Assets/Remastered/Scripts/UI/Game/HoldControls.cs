using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Holding a side pushes the creatures that way. A faint chevron on each side shows where to press;
// while a side is held, an arrow behind every creature shows the push.
public class HoldControls : SideControls {

    // HUD units (the canvas is 2208 wide).
    static readonly Vector2 chevronSize = new Vector2(84f, 151f);
    static readonly Vector2 chevronPosition = new Vector2(122f, 270f); // from the bottom corner on its side
    const float idleAlpha = 0.35f;
    const float heldAlpha = 0.8f;
    const float otherAlpha = 0.15f;

    readonly List<PushArrow> arrows = new List<PushArrow>();
    Image left, right;

    protected override ETouchStyle Style {
        get { return ETouchStyle.Hold; }
    }

    public int ArrowsShown {
        get {
            int n = 0;
            foreach (PushArrow arrow in arrows) {
                if (arrow.gameObject.activeSelf) n++;
            }
            return n;
        }
    }

    public override void Awake() {
        base.Awake();
        left = AddChevron(0f, chevronPosition.x, -1f);
        right = AddChevron(1f, -chevronPosition.x, 1f);
        Refresh();
    }

    Image AddChevron(float anchorX, float x, float facing) {
        Image image = AddShape(transform, "Chevron", HudShapes.Chevron, chevronSize, Color.white);
        RectTransform rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0f);
        rt.anchoredPosition = new Vector2(x, chevronPosition.y);
        rt.localScale = new Vector3(facing, 1f, 1f);
        return image;
    }

    protected override void Refresh() {
        base.Refresh();
        if (left == null || right == null) return;
        SetAlpha(left, -1f);
        SetAlpha(right, 1f);
    }

    void SetAlpha(Image chevron, float side) {
        float alpha = HeldSide == 0f ? idleAlpha : HeldSide == side ? heldAlpha : otherAlpha;
        chevron.color = new Color(1f, 1f, 1f, alpha);
    }

    // After the camera and the creatures have moved.
    void LateUpdate() {
        int used = 0;
        List<Koboto> creatures = Creatures;
        if (Visible && HeldSide != 0f && creatures != null) {
            foreach (Koboto koboto in creatures) {
                Vector2 centre;
                float radius;
                if (!Locate(koboto, out centre, out radius)) continue;
                if (used == arrows.Count) arrows.Add(PushArrow.Create(transform));
                arrows[used++].Follow(centre, radius, HeldSide);
            }
        }
        for (int i = 0; i < arrows.Count; i++) {
            arrows[i].gameObject.SetActive(i < used);
        }
    }
}
