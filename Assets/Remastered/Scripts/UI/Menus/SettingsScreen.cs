using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The settings screen and the button that opens it, at the top left of the menus and levels: how touch
// steers, the music and effects volumes, shadows and, for now, a switch that opens every level. The editor and
// development builds also get the strength and ramp-up time of the touch and arrow key steering. The game stops while it is open.
public class SettingsScreen : MonoBehaviour {

    // In HUD units: the canvas is 2208 wide, like the HUD's.
    const float panelWidth = 1500f;
    const float titleHeight = 140f;
    const float rowHeight = 125f;
    const float margin = 50f;
    const float labelWidth = 480f;

    static readonly Color teal = new Color32(127, 170, 166, 255);
    static readonly Color trackColor = new Color32(22, 34, 36, 255);
    static readonly Color notChosen = new Color(0.45f, 0.5f, 0.5f, 1f);

    static SettingsScreen instance;
    static int closedFrame = -1;

    RectTransform root;
    Button button;
    GameObject panel;
    Action refresh; // shows the current choices
    AudioSource sample;
    float timeScaleBefore;
    bool allLevelsBefore;

    // Also true for the rest of the frame it closes in, so the same key or click does nothing else.
    public static bool IsOpen {
        get { return instance != null && (instance.panel != null || closedFrame == Time.frameCount); }
    }

    // Settings for making the game rather than playing it.
    public static bool DevelopmentOptions {
        get { return Application.isEditor || Debug.isDebugBuild; }
    }

    // "All levels open". In release builds too while the game is being tested: to keep it out of them
    // again, return DevelopmentOptions.
    public static bool AllLevelsOption {
        get { return true; }
    }

    void Awake() {
        instance = this;
        root = MenuParts.AddCanvas("Settings", 1000);
        DontDestroyOnLoad(root.gameObject);

        Image icon = MenuParts.AddImage(root, "SettingsButton", HudShapes.Gear, Color.white);
        MenuParts.Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(MenuParts.IconInset.x, -MenuParts.IconInset.y), Vector2.one * MenuParts.IconSize);
        button = MenuParts.AddButton(icon, Open);
        button.gameObject.SetActive(false);
    }

    void Start() {
        SoundSettings.Apply();
        ShadowSettings.Apply();
    }

    void OnDestroy() {
        if (panel != null) {
            Time.timeScale = timeScaleBefore;
            Sfx.SetSettingsOpen(false);
        }
        if (root != null) Destroy(root.gameObject);
    }

    void Update() {
        if (panel != null && Input.GetKeyDown(KeyCode.Escape)) Close();
        bool show = panel == null && CanOpen;
        if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
    }

    // In the menus, and in a level that is being played or is paused.
    static bool CanOpen {
        get {
            GameManager game = GameManager.Instance;
            if (game == null || AppController.Instance == null || AppController.Instance.InTransition
                || LevelListMenu.IsOpenOrJustClosed) return false;
            return (game.currentState & (EGameState.Unloaded | EGameState.Play | EGameState.Paused)) != 0;
        }
    }

    public void Open() {
        if (panel != null || !CanOpen) return;
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;
        Sfx.SetSettingsOpen(true);
        allLevelsBefore = ProgressManager.AllLevelsPlayable;
        button.gameObject.SetActive(false);
        Build();
        refresh();
    }

    public void Close() {
        if (panel == null) return;
        Destroy(panel);
        panel = null;
        refresh = null;
        closedFrame = Time.frameCount;
        Time.timeScale = timeScaleBefore;
        Sfx.SetSettingsOpen(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        PlayerPrefs.Save();
        if (ProgressManager.AllLevelsPlayable != allLevelsBefore) AppController.Instance.PlayableLevelsChanged();
    }

    void Build() {
        // Dims the game and keeps presses from reaching it.
        Image blocker = MenuParts.AddImage(root, "Panel", null, new Color(0f, 0f, 0f, 0.5f));
        MenuParts.Stretch(blocker.rectTransform);
        panel = blocker.gameObject;

        int rows = 4 + (DevelopmentOptions ? 2 : 0) + (AllLevelsOption ? 1 : 0);
        float height = titleHeight + rows * rowHeight + margin * 0.5f;
        Image box = MenuParts.AddImage(blocker.transform, "Box", HudShapes.Circle, MenuParts.PanelColor);
        box.type = Image.Type.Sliced;
        box.rectTransform.sizeDelta = new Vector2(panelWidth, height);
        // Shrinks to fit a very wide, low window.
        box.rectTransform.localScale = Vector3.one * Mathf.Min(1f, root.rect.height * 0.96f / height);

        Text title = MenuParts.AddText(box.transform, "Settings", 84, TextAnchor.MiddleLeft);
        MenuParts.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(margin, -10f), new Vector2(800f, titleHeight - 10f));
        Button close = MenuParts.AddBox(box.transform, "Close", Close);
        MenuParts.Place((RectTransform)close.transform, Vector2.one, new Vector2(-margin, -25f), new Vector2(260f, 95f));

        int row = 0;
        StyleRow(AddRow(box.transform, row++, "Touch controls"));
        AddSlider(AddRow(box.transform, row++, "Music"), "MusicSlider", () => SoundSettings.Music, x => SoundSettings.Music = x);
        Slider sfx = AddSlider(AddRow(box.transform, row++, "Sound effects"), "SfxSlider",
            () => SoundSettings.Sfx, x => SoundSettings.Sfx = x);
        var released = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        released.callback.AddListener(e => PlaySample());
        sfx.gameObject.AddComponent<EventTrigger>().triggers.Add(released);
        AddToggle(AddRow(box.transform, row++, "Shadows"), "Shadows", () => ShadowSettings.On, x => ShadowSettings.On = x);

        if (DevelopmentOptions) {
            AddSlider(AddRow(box.transform, row++, "Move strength"), "StrengthSlider", () => TouchSettings.Strength,
                x => TouchSettings.Set(TouchSettings.Style, Mathf.Round(x * 20f) / 20f));
            const float longest = TouchSettings.LongestRampTime;
            AddSlider(AddRow(box.transform, row++, "Ramp-up time"), "RampSlider", () => TouchSettings.RampTime / longest,
                x => TouchSettings.RampTime = Mathf.Round(x * longest * 100f) / 100f, () => TouchSettings.RampTime.ToString("0.00") + "s");
        }
        if (AllLevelsOption) AllLevelsRow(AddRow(box.transform, row++, "All levels open"));
    }

    void StyleRow(RectTransform row) {
        ETouchStyle[] styles = TouchSettings.Choices;
        const float gap = 20f;
        float width = (row.rect.width - gap * (styles.Length - 1)) / styles.Length;
        for (int i = 0; i < styles.Length; i++) {
            ETouchStyle style = styles[i];
            Button choice = MenuParts.AddBox(row, style.ToString(), () => {
                TouchSettings.Set(style, TouchSettings.Strength);
                refresh();
            });
            MenuParts.Place((RectTransform)choice.transform, new Vector2(0f, 0.5f), new Vector2(i * (width + gap), 0f), new Vector2(width, 95f));
            refresh += () => Choose(choice, TouchSettings.Style == style);
        }
    }

    void AllLevelsRow(RectTransform row) {
        AddToggle(row, "AllLevels", () => ProgressManager.AllLevelsPlayable, x => ProgressManager.AllLevelsPlayable = x);
        Text note = MenuParts.AddText(row, "Progress is not saved while on", 48, TextAnchor.MiddleLeft);
        MenuParts.Place(note.rectTransform, new Vector2(0f, 0.5f), new Vector2(210f, 0f), new Vector2(row.rect.width - 210f, 95f));
    }

    static void Choose(Button choice, bool chosen) {
        choice.image.color = chosen ? Color.white : notChosen;
    }

    // A blip at the new volume, as few effects play while the game is stopped.
    void PlaySample() {
        if (sample == null) {
            const int rate = 22050;
            var data = new float[rate / 6];
            for (int i = 0; i < data.Length; i++) {
                float t = i / (float)rate;
                data[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Exp(-t * 25f) * Mathf.Min(1f, t * 400f);
            }
            AudioClip clip = AudioClip.Create("SettingsSample", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            sample = gameObject.AddComponent<AudioSource>();
            sample.playOnAwake = false;
            sample.clip = clip;
            sample.outputAudioMixerGroup = SoundSettings.SfxGroup;
        }
        sample.Play();
    }

    #region Parts

    // The part of a row right of its label.
    RectTransform AddRow(Transform box, int index, string label) {
        float y = -titleHeight - index * rowHeight;
        Text text = MenuParts.AddText(box, label, 60, TextAnchor.MiddleLeft);
        MenuParts.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(margin, y), new Vector2(labelWidth, rowHeight));
        var row = (RectTransform)new GameObject(label + " row", typeof(RectTransform)).transform;
        row.SetParent(box, false);
        MenuParts.Place(row, new Vector2(0f, 1f), new Vector2(margin + labelWidth, y),
            new Vector2(panelWidth - 2f * margin - labelWidth, rowHeight));
        return row;
    }

    // A button that says On or Off.
    void AddToggle(RectTransform row, string toggleName, Func<bool> get, Action<bool> set) {
        Button toggle = MenuParts.AddBox(row, toggleName, () => {
            set(!get());
            refresh();
        });
        MenuParts.Place((RectTransform)toggle.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(180f, 95f));
        Text label = toggle.GetComponentInChildren<Text>();
        refresh += () => {
            label.text = get() ? "On" : "Off";
            Choose(toggle, get());
        };
    }

    // Shows the value as a percentage unless told otherwise.
    Slider AddSlider(RectTransform row, string sliderName, Func<float> get, Action<float> set, Func<string> show = null) {
        const float knob = 80f;
        const float numberWidth = 150f;
        // The clear image makes the whole height of the row take presses.
        Image area = MenuParts.AddImage(row, sliderName, null, Color.clear);
        MenuParts.Place(area.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(row.rect.width - numberWidth, rowHeight - 10f));

        AddBar(area.transform, "Track", trackColor);
        RectTransform fillArea = AddBar(area.transform, "Fill area", Color.clear);
        Image fill = MenuParts.AddImage(fillArea, "Fill", HudShapes.Circle, teal);
        fill.type = Image.Type.Sliced;
        fill.raycastTarget = false;
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = (RectTransform)new GameObject("Handle area", typeof(RectTransform)).transform;
        handleArea.SetParent(area.transform, false);
        MenuParts.Stretch(handleArea);
        handleArea.offsetMin = new Vector2(knob * 0.5f, 0f);
        handleArea.offsetMax = new Vector2(-knob * 0.5f, 0f);
        Image handle = MenuParts.AddImage(handleArea, "Handle", HudShapes.Circle, Color.white);
        handle.preserveAspect = true;
        handle.rectTransform.sizeDelta = new Vector2(knob, 0f);

        Text number = MenuParts.AddText(row, "", 56, TextAnchor.MiddleRight);
        MenuParts.Place(number.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(numberWidth, rowHeight));

        var slider = area.gameObject.AddComponent<Slider>();
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        refresh += () => {
            slider.SetValueWithoutNotify(get());
            number.text = show != null ? show() : Mathf.RoundToInt(get() * 100f) + "%";
        };
        slider.onValueChanged.AddListener(x => {
            set(x);
            refresh();
        });
        return slider;
    }

    static RectTransform AddBar(Transform parent, string barName, Color color) {
        Image bar = MenuParts.AddImage(parent, barName, HudShapes.Circle, color);
        bar.type = Image.Type.Sliced;
        bar.raycastTarget = false;
        bar.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        bar.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        bar.rectTransform.sizeDelta = new Vector2(-20f, 36f);
        return bar.rectTransform;
    }

    #endregion
}
