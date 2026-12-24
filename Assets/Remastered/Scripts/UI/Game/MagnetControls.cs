using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Holding a side pulls the creatures towards a magnet there. Both magnets are faint and grey, prongs
// facing inwards; the held one turns solid and slides to the height of one creature (the right one no
// higher than the bottom of the tool buttons), and wavy lines run to it from that creature: the one nearest
// that side of those on the screen. The others are pulled too, but more lines would be confusing.
public class MagnetControls : SideControls {

    // HUD units (the canvas is 2208 wide).
    static readonly Vector2 magnetSize = new Vector2(180f, 160f);
    static readonly Vector2 home = new Vector2(174f, 230f); // from the bottom corner on its side
    const float heldScale = 1.2f;
    const float idleAlpha = 0.5f;
    const float otherAlpha = 0.3f;
    const float slideTime = 0.08f;
    const float gap = 20f;
    const float prongX = 80f; // from the magnet's middle to the ends of its prongs
    const float prongY = 49f;
    const float switchDistance = 60f; // so the lines do not flicker between creatures that are level

    // The top of a magnet that is not held, from the bottom of the screen.
    public static float RestingTop {
        get { return home.y + magnetSize.y * 0.5f; }
    }

    class Magnet {
        public Image image;
        public float side;
        public float height; // from the middle of the screen
        public float speed;
    }

    Magnet left, right;
    MagnetWaves waves;
    Koboto target;
    float targetSide;
    LoopSound hum;

    protected override ETouchStyle Style {
        get { return ETouchStyle.Magnets; }
    }

    // Room to tap around the creatures, which the camera keeps near the middle.
    protected override float DeadWidth {
        get { return 1f / 3f; }
    }

    // The creature with lines to the magnet, or null.
    public Koboto Target {
        get { return target; }
    }

    // How far the held magnet is above or below that creature, in HUD units.
    public float HeightError { get; private set; }

    public override void Awake() {
        base.Awake();
        waves = MagnetWaves.Create(transform);
        left = AddMagnet(-1f);
        right = AddMagnet(1f);
        hum = LoopSound.On(Sfx.AddSource(gameObject, ESound.MagnetHum));
        Refresh();
    }

    Magnet AddMagnet(float side) {
        Image image = AddShape(transform, "Magnet", HudShapes.MagnetOff, magnetSize, Color.white);
        RectTransform rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(side < 0f ? 0f : 1f, 0.5f);
        return new Magnet { image = image, side = side, height = float.NaN };
    }

    protected override void Refresh() {
        base.Refresh();
        if (left == null || right == null) return;
        Show(left);
        Show(right);
    }

    // The next press starts from the magnets' corners.
    protected override void Release() {
        base.Release();
        if (left == null || right == null) return;
        left.height = right.height = float.NaN;
        left.speed = right.speed = 0f;
        target = null;
    }

    void Show(Magnet magnet) {
        bool held = HeldSide == magnet.side;
        magnet.image.sprite = held ? HudShapes.MagnetOn : HudShapes.MagnetOff;
        magnet.image.color = new Color(1f, 1f, 1f, held ? 1f : HeldSide == 0f ? idleAlpha : otherAlpha);
        float size = held ? heldScale : 1f;
        magnet.image.rectTransform.localScale = new Vector3(magnet.side * size, size, 1f);
    }

    // After the camera and the creatures have moved.
    void LateUpdate() {
        waves.Clear();
        target = Visible && HeldSide != 0f ? ChooseTarget(HeldSide, HeldSide == targetSide ? target : null) : null;
        targetSide = HeldSide;
        if (!Visible) return;
        if (HeldSide != 0f) hum.Hold();

        Vector2 centre;
        float radius;
        bool aimed = Locate(target, out centre, out radius);
        Slide(left, aimed, centre.y);
        Slide(right, aimed, centre.y);
        if (!aimed) return;

        Magnet magnet = HeldSide < 0f ? left : right;
        HeightError = magnet.height - centre.y;
        float prongs = magnet.side * (rect.rect.width * 0.5f - home.x - prongX * heldScale - gap);
        float from = centre.x + magnet.side * (radius + gap);
        if ((prongs - from) * magnet.side <= 0f) return; // already at the magnet
        for (int i = -1; i <= 1; i += 2) {
            waves.Add(new Vector2(from, centre.y + i * 12f), new Vector2(prongs, magnet.height + i * prongY * heldScale));
        }
    }

    // The creature on the screen that is nearest the side, or the selected one if none is. Keeps to the
    // current one until another is clearly nearer.
    Koboto ChooseTarget(float side, Koboto current) {
        List<Koboto> creatures = Creatures;
        if (creatures == null) return null;
        Koboto best = null;
        float bestX = 0f;
        foreach (Koboto koboto in creatures) {
            Vector2 centre;
            float radius;
            if (!Locate(koboto, out centre, out radius) || !hud.OnScreen(centre)) continue;
            float x = centre.x * side + (koboto == current ? switchDistance : 0f);
            if (best != null && x <= bestX) continue;
            best = koboto;
            bestX = x;
        }
        return best != null ? best : GameManager.Instance.currentLevel.GetSelectedKoboto();
    }

    // Towards the creature's height while held, and back to its corner when let go.
    void Slide(Magnet magnet, bool aimed, float creatureHeight) {
        float half = rect.rect.height * 0.5f;
        float to = home.y - half;
        if (HeldSide == magnet.side && aimed) {
            float limit = half - magnetSize.y * 0.5f * heldScale; // stays on the screen
            float highest = limit;
            if (magnet.side > 0f && hud != null) {
                highest = Mathf.Clamp(hud.MagnetLimit - magnetSize.y * 0.5f * heldScale - half, to, limit);
            }
            to = Mathf.Clamp(creatureHeight, -limit, highest);
        }
        if (float.IsNaN(magnet.height)) magnet.height = to;
        if (Time.deltaTime > 0f) magnet.height = Mathf.SmoothDamp(magnet.height, to, ref magnet.speed, slideTime);
        magnet.image.rectTransform.anchoredPosition = new Vector2(-magnet.side * home.x, magnet.height);
    }
}
