using UnityEngine;

// Simple shapes for the on-screen controls, drawn in code (white, to be tinted, except the magnets, gear and menu arrows).
// They point right; the magnets are for the right side, with their prongs to the left.
public static class HudShapes {

    static Sprite circle, arrow, chevron, line, magnetOff, magnetOn, gear, arrowLeft, arrowRight;

    // Has borders, so a sliced image of it is a pill.
    public static Sprite Circle {
        get {
            if (circle == null) circle = Draw(128, 128, 63.5f, 63f, new Vector2(64f, 64f));
            return circle;
        }
    }

    // 144 x 128.
    public static Sprite Arrow {
        get {
            if (arrow == null) arrow = Draw(144, 128, 5f, 0f,
                new Vector2(14f, 44f), new Vector2(74f, 44f), new Vector2(74f, 14f), new Vector2(132f, 64f),
                new Vector2(74f, 114f), new Vector2(74f, 84f), new Vector2(14f, 84f));
            return arrow;
        }
    }

    // 80 x 144.
    public static Sprite Chevron {
        get {
            if (chevron == null) chevron = Draw(80, 144, 5f, 0f,
                new Vector2(10f, 12f), new Vector2(40f, 12f), new Vector2(70f, 72f),
                new Vector2(40f, 132f), new Vector2(10f, 132f), new Vector2(40f, 72f));
            return chevron;
        }
    }

    // 64 x 8, with round ends.
    public static Sprite Line {
        get {
            if (line == null) line = Draw(64, 8, 3.5f, 0f, new Vector2(4f, 4f), new Vector2(60f, 4f));
            return line;
        }
    }

    // 216 x 192.
    public static Sprite MagnetOff {
        get {
            if (magnetOff == null) magnetOff = DrawMagnet(new Color32(169, 179, 179, 255), new Color32(111, 123, 123, 255),
                new Color32(213, 219, 219, 255), new Color32(152, 163, 163, 255));
            return magnetOff;
        }
    }

    public static Sprite MagnetOn {
        get {
            if (magnetOn == null) magnetOn = DrawMagnet(new Color32(226, 59, 59, 255), new Color32(143, 31, 36, 255),
                new Color32(242, 245, 245, 255), new Color32(169, 180, 182, 255));
            return magnetOn;
        }
    }

    // 160 x 160. Coloured and shaded like the pause and back buttons.
    public static Sprite Gear {
        get {
            if (gear == null) gear = DrawIcon(GearDistance);
            return gear;
        }
    }

    // 160 x 160, in the gear's colours.
    public static Sprite ArrowRight {
        get {
            if (arrowRight == null) arrowRight = DrawIcon(MenuArrowDistance);
            return arrowRight;
        }
    }

    public static Sprite ArrowLeft {
        get {
            if (arrowLeft == null) arrowLeft = DrawIcon(p => MenuArrowDistance(new Vector2(-p.x, p.y)));
            return arrowLeft;
        }
    }

    static readonly Vector2[] menuArrow = {
        new Vector2(-34f, -58f), new Vector2(-6f, -58f), new Vector2(38f, 0f),
        new Vector2(-6f, 58f), new Vector2(-34f, 58f), new Vector2(8f, 0f)
    };

    static float MenuArrowDistance(Vector2 p) {
        return Distance(p, menuArrow) - 8f;
    }

    // A teal icon with a darker side and a shadow, from the distance outside its shape (less than 0 inside).
    static Sprite DrawIcon(System.Func<Vector2, float> distance) {
        const int size = 160;
        Color face = new Color32(127, 170, 166, 255);
        Color side = new Color32(84, 122, 119, 255);
        Color shadow = new Color(0.1f, 0.15f, 0.15f, 1f);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                var p = new Vector2(x + 0.5f - 78f, y + 0.5f - 84f);
                float front = Mathf.Clamp01(0.5f - distance(p));
                float back = Mathf.Clamp01(0.5f - distance(p + new Vector2(-3f, 6f)));
                float dark = 0.55f * Mathf.Clamp01(0.5f - distance(p + new Vector2(-5f, 9f)) / 5f);
                // Paler towards the top left, where the other icons' light comes from.
                Color c = Color.Lerp(face, Color.white, 0.12f * Mathf.Clamp01((p.y - p.x) / 110f));
                float a = back + dark * (1f - back);
                Color under = a > 0f ? (side * back + shadow * (dark * (1f - back))) / a : shadow;
                float alpha = front + a * (1f - front);
                Color mixed = alpha > 0f ? (c * front + under * (a * (1f - front))) / alpha : shadow;
                mixed.a = alpha;
                pixels[y * size + x] = mixed;
            }
        }
        return MakeSprite(size, size, pixels, 0f);
    }

    // Roughly the distance outside a gear centred on 0, less than 0 inside it.
    static float GearDistance(Vector2 p) {
        const int teeth = 8;
        const float body = 52f, tip = 72f, hole = 23f;
        float r = p.magnitude;
        float step = 2f * Mathf.PI / teeth;
        float angle = Mathf.Repeat(Mathf.Atan2(p.y, p.x) + step * 0.5f, step) - step * 0.5f;
        float along = r * Mathf.Cos(angle), across = Mathf.Abs(r * Mathf.Sin(angle));
        // Teeth narrow towards the tip.
        float tooth = Mathf.Max(along - tip, across - Mathf.Lerp(17f, 11f, (along - body) / (tip - body)));
        return Mathf.Max(Mathf.Min(r - body, tooth), hole - r);
    }

    // A horseshoe magnet with pale ends to its prongs, and a darker copy below for depth.
    static Sprite DrawMagnet(Color32 body, Color32 bodyShade, Color32 ends, Color32 endsShade) {
        const int width = 216, height = 192;
        const float endsWidth = 48f;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float front = MagnetAlpha(p);
                float back = MagnetAlpha(p + new Vector2(-6f, 12f));
                Color f = Color.Lerp(ends, body, Mathf.Clamp01(p.x - magnetLeft - endsWidth + 0.5f));
                Color b = Color.Lerp(endsShade, bodyShade, Mathf.Clamp01(p.x - 6f - magnetLeft - endsWidth + 0.5f));
                float alpha = front + back * (1f - front);
                Color c = alpha > 0f ? (f * front + b * (back * (1f - front))) / alpha : f;
                c.a = alpha;
                pixels[y * width + x] = c;
            }
        }
        return MakeSprite(width, height, pixels, 0f);
    }

    const float magnetLeft = 4f;

    static float MagnetAlpha(Vector2 p) {
        const float bendX = 116f, middleY = 102f, bendRadius = 56f, halfThickness = 28f;
        // The distance from the middle: two straight prongs, joined by a half circle on the right.
        float fromMiddle = p.x < bendX ? Mathf.Abs(p.y - middleY) : (p - new Vector2(bendX, middleY)).magnitude;
        float outside = Mathf.Max(Mathf.Abs(fromMiddle - bendRadius) - halfThickness, magnetLeft - p.x);
        return Mathf.Clamp01(0.5f - outside);
    }

    // A polygon (or a point or line) grown by a radius, which rounds its corners.
    static Sprite Draw(int width, int height, float radius, float border, params Vector2[] points) {
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                float alpha = Mathf.Clamp01(radius + 0.5f - Distance(new Vector2(x + 0.5f, y + 0.5f), points));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(255f * alpha));
            }
        }
        return MakeSprite(width, height, pixels, border);
    }

    static Sprite MakeSprite(int width, int height, Color32[] pixels, float border) {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, Vector4.one * border);
    }

    // Distance from p to the shape, 0 inside it.
    static float Distance(Vector2 p, Vector2[] points) {
        bool inside = false;
        float nearest = float.MaxValue;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++) {
            Vector2 a = points[i], b = points[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) {
                inside = !inside;
            }
            Vector2 edge = b - a;
            float t = edge.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, edge) / edge.sqrMagnitude) : 0f;
            nearest = Mathf.Min(nearest, (a + edge * t - p).magnitude);
        }
        return inside ? 0f : nearest;
    }
}
