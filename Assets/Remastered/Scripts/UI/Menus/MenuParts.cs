using UnityEngine;
using UnityEngine.UI;

// Makes the buttons, texts and panels of the menus that are built in code (SettingsScreen, WorldSelect,
// WorldMap), in the style of the HUD and the pause menu. Sizes are in HUD units: the canvas is 2208 wide.
public static class MenuParts {

    // The size of the icon buttons in the corners, and how far they are from the edges.
    public const float IconSize = 100f;
    public static readonly Vector2 IconInset = new Vector2(64f, 40f);

    public static readonly Color PanelColor = new Color32(38, 58, 60, 245);

    static Font font;

    static Font Font {
        get {
            if (font == null) font = Resources.Load<Font>("Fonts/AristaLarge");
            return font;
        }
    }

    // A canvas over everything drawn by the cameras, in the HUD's units.
    public static RectTransform AddCanvas(string canvasName, int order) {
        var obj = new GameObject(canvasName, typeof(RectTransform));
        var canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(2208f, 1242f);
        scaler.matchWidthOrHeight = 0f;
        obj.AddComponent<GraphicRaycaster>();
        return (RectTransform)obj.transform;
    }

    // A button like the pause menu's.
    public static Button AddBox(Transform parent, string label, UnityEngine.Events.UnityAction pressed) {
        Image image = AddImage(parent, label, GameManager.Instance.gameUI.ButtonSprite, Color.white);
        image.type = Image.Type.Sliced;
        Stretch(AddText(image.transform, label, 56, TextAnchor.MiddleCenter).rectTransform);
        return AddButton(image, pressed);
    }

    // Clicks when pressed, unless what it does has a sound of its own.
    public static Button AddButton(Image image, UnityEngine.Events.UnityAction pressed, bool click = true) {
        var result = image.gameObject.AddComponent<Button>();
        result.navigation = new Navigation { mode = Navigation.Mode.None };
        result.onClick.AddListener(pressed);
        if (click) Sfx.AddClick(result);
        return result;
    }

    public static Text AddText(Transform parent, string text, int size, TextAnchor alignment) {
        var obj = new GameObject("Text", typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        var result = obj.AddComponent<Text>();
        result.font = Font;
        result.fontSize = size;
        result.alignment = alignment;
        result.text = text;
        result.horizontalOverflow = HorizontalWrapMode.Overflow;
        result.verticalOverflow = VerticalWrapMode.Overflow;
        result.raycastTarget = false;
        return result;
    }

    public static Image AddImage(Transform parent, string imageName, Sprite sprite, Color color) {
        var obj = new GameObject(imageName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        var image = obj.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        return image;
    }

    public static void Place(RectTransform rect, Vector2 corner, Vector2 position, Vector2 size) {
        rect.anchorMin = rect.anchorMax = rect.pivot = corner;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    public static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
    }
}
