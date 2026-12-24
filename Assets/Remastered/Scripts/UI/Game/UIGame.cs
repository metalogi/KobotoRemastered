using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UIGame : KobotoMono {

    public RectTransform attachmentButtonParent;
    public RectTransform navButtonParent;
    public RectTransform navButtonGroupWin;
    public RectTransform buttonGroupPauseMenu;


    // The tool buttons, in HUD units (the canvas is 2208 wide): a column in the top right corner that
    // ends above the right magnet in its corner. Up to three are large, to be easy to press; the few
    // levels with four have smaller ones. They shrink when they would not fit (on a phone with the
    // browser's bars showing).
    const int fewTools = 3;
    const float fewToolSize = 210f;
    const float toolSize = 150f;
    const float fewToolsTop = 24f; // from the top of the screen
    const float toolsTop = 40f;
    const float toolsRight = 64f; // from the right of the screen
    const float toolGap = 16f; // between four tools and the magnet
    const float magnetOverlap = 40f; // how far the held magnet may go behind the last of a few tools

    GameManager game;
    Dictionary<EAttachmentType, UIAttachmentButton> attachmentButtons;
    CanvasGroup attachmentButtonGroup;
    RectTransform currentNavButtons = null;
    Animator navButtonAnimator;
    RectTransform root;
    WheelHint wheelHint;

    // The picture behind the pause menu's buttons, for other screens to match.
    public Sprite ButtonSprite {
        get { return buttonGroupPauseMenu.GetComponentInChildren<Image>(true).sprite; }
    }

    public void Init(GameManager gameManger) {
        root = (RectTransform)transform;
        attachmentButtonGroup = attachmentButtonParent.GetComponent<CanvasGroup> ();
        game = gameManger;
        attachmentButtons = new Dictionary<EAttachmentType, UIAttachmentButton>();

        foreach (var attachmentButton in attachmentButtonParent.GetComponentsInChildren<UIAttachmentButton>()) {
            attachmentButton.Init(this);
            // So that they grow about their middles (WheelHint). The layout places them the same.
            ((RectTransform)attachmentButton.transform).pivot = new Vector2(0.5f, 0.5f);
            attachmentButtons.Add(attachmentButton.attachmentType, attachmentButton);
        }
        Sfx.AddClicks(gameObject);
        wheelHint = WheelHint.Create(this, attachmentButtonParent);
        navButtonAnimator = navButtonParent.GetComponent<Animator>();
        SelectionMarker.Create(this); // the touch controls go behind it
        TouchControl.Create<TouchSlider>(root);
        TouchControl.Create<HoldControls>(root);
        TouchControl.Create<MagnetControls>(root);
    }

    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        switch(gameState) {
        case EGameState.Play:
            ShowAttachmentButtons(game.currentLevel.availableAttachments);
            break;
        case EGameState.Won:
            ShowNavButtons (navButtonGroupWin);
            break;
        case EGameState.Paused:
            ShowNavButtons(buttonGroupPauseMenu);
            break;
        }
    }

    protected override void WillExitGameState(EGameState gameState, EGameState toState) {
        base.WillExitGameState(gameState, toState);
        switch(gameState) {
        case EGameState.Play:
            HideAttachmentButtons();
            break;
        case EGameState.Won:
        case EGameState.Paused:
            HideNavButtons();
            break;
        }
    }

    const float creatureRadius = 0.7f; // metres

    // Where a living creature is on the HUD, from the middle of the screen, and about how wide it is
    // from its middle, in HUD units. False if there is nothing to show.
    public bool Locate(Koboto koboto, out Vector2 centre, out float radius) {
        centre = Vector2.zero;
        radius = 0f;
        Level level = game != null ? game.currentLevel : null;
        Camera cam = level != null && level.cameraController != null ? level.cameraController.mainCamera : null;
        if (cam == null || koboto == null || koboto.currentState != KobotoState.Alive) return false;

        Vector3 middle = cam.WorldToScreenPoint(koboto.Center);
        if (middle.z <= 0f) return false;
        centre = FromScreen(middle);
        radius = Mathf.Abs(FromScreen(cam.WorldToScreenPoint(koboto.Center + cam.transform.right * creatureRadius)).x - centre.x);
        return true;
    }

    // A position in pixels, as HUD units from the middle of the screen.
    public Vector2 FromScreen(Vector2 pixels) {
        Vector2 point;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pixels, null, out point);
        return point - root.rect.center;
    }

    // Whether a position from Locate is on the screen.
    public bool OnScreen(Vector2 position) {
        Vector2 half = root.rect.size * 0.5f;
        return Mathf.Abs(position.x) <= half.x && Mathf.Abs(position.y) <= half.y;
    }

    void ShowNavButtons(RectTransform buttonGroupTransform) {
        if (currentNavButtons != null) {
            currentNavButtons.SetParent(root, false);
            currentNavButtons.gameObject.SetActive(false);
        }
        currentNavButtons = buttonGroupTransform;
        buttonGroupTransform.SetParent(navButtonParent, false);
        buttonGroupTransform.gameObject.SetActive(true);
        navButtonAnimator.SetTrigger("Show");

    }

    void HideNavButtons() {
        navButtonAnimator.SetTrigger("Hide");
    }

    // Turning the phone, or the browser's bars coming and going.
    void OnRectTransformDimensionsChange() {
        FitAttachmentButtons();
    }

    // How high the top of the held right magnet may go, from the bottom of the screen.
    public float MagnetLimit { get; private set; }

    // How large that many tool buttons are on a HUD of that height.
    public static float ToolSize(int shown, float hudHeight) {
        bool few = shown <= fewTools;
        float room = hudHeight - (few ? fewToolsTop : toolsTop + toolGap) - MagnetControls.RestingTop;
        return Mathf.Clamp(room / Mathf.Max(1, shown), 0f, few ? fewToolSize : toolSize);
    }

    void FitAttachmentButtons() {
        if (attachmentButtons == null) return;
        int shown = 0;
        foreach (var button in attachmentButtons.Values) {
            if (button.gameObject.activeSelf) shown++;
        }
        bool few = shown <= fewTools;
        float top = few ? fewToolsTop : toolsTop;
        float size = ToolSize(shown, root.rect.height);
        float bottom = root.rect.height - top - size * shown;
        MagnetLimit = bottom + (few ? magnetOverlap : 0f);
        attachmentButtonParent.anchoredPosition = new Vector2(-toolsRight, -top);
        attachmentButtonParent.sizeDelta = new Vector2(size, -top - bottom);
        foreach (var button in attachmentButtons.Values) {
            var layout = button.GetComponent<LayoutElement>();
            layout.preferredWidth = layout.preferredHeight = size;
        }
    }

    public override void OnEnable() {
        base.OnEnable();
        Level.ToolCountsChanged += UpdateToolCounts;
    }

    public override void OnDisable() {
        base.OnDisable();
        Level.ToolCountsChanged -= UpdateToolCounts;
    }

    void UpdateToolCounts() {
        if (attachmentButtons == null || game == null || game.currentLevel == null) return;
        foreach (var kvp in attachmentButtons) {
            if (kvp.Key == EAttachmentType.Jetpack) continue;
            kvp.Value.ShowToolsLeft(game.currentLevel.ToolsLeft(kvp.Key));
        }
    }

    void ShowAttachmentButtons(List<EAttachmentType> availableAttachments) {
        foreach (var kvp in attachmentButtons) {
            kvp.Value.Show (availableAttachments.Contains (kvp.Key));
        }
        FitAttachmentButtons();
        UpdateToolCounts();
        attachmentButtonGroup.alpha = 1f;
        attachmentButtonGroup.interactable = true;
        attachmentButtonGroup.blocksRaycasts = true;
    }

    // Where a tool's button is and how tall, in pixels. False if it is not showing.
    public bool LocateButton(EAttachmentType type, out Vector2 centre, out float size) {
        centre = Vector2.zero;
        size = 0f;
        UIAttachmentButton button;
        if (attachmentButtons == null || !attachmentButtons.TryGetValue(type, out button) || !button.gameObject.activeInHierarchy) {
            return false;
        }
        // The HUD is a screen overlay, so its world positions are pixels.
        var corners = new Vector3[4];
        ((RectTransform)button.transform).GetWorldCorners(corners);
        centre = 0.5f * (corners[0] + corners[2]);
        size = corners[2].y - corners[0].y;
        return true;
    }

    // The button for wheels that the level has and has not run out of, or null.
    public UIAttachmentButton WheelsButton() {
        foreach (var type in new[] { EAttachmentType.Wheels, EAttachmentType.DoubleWheels }) {
            UIAttachmentButton button;
            if (attachmentButtons.TryGetValue(type, out button) && button.gameObject.activeInHierarchy
                && game.currentLevel.ToolsLeft(type) != 0) {
                return button;
            }
        }
        return null;
    }

    void HideAttachmentButtons() {
        attachmentButtonGroup.alpha = 0f;
        attachmentButtonGroup.interactable = false;
        attachmentButtonGroup.blocksRaycasts = false;
    }


    public void AttachmentButtonPressed(UIAttachmentButton button, EAttachmentType type) {
        wheelHint.Clear();
        game.AttachmentButtonPressed(type);

    }

    public void JetpackButtonPressed(UIAttachmentButton button)
    {
        game.JetpackButtonPressed();
    }


    public void NextLevelButtonPressed(){
        game.LoadNextLevel();
    }

    public void RestartButtonPressed() {
        game.RestartCurrentLevel();
    }

    public void ResumeButtonPressed() {
        game.ResumeCurrentLevel();
    }

    public void MenuButtonPressed() {
        game.ReturnToMenu();
    }

    public void PauseButtonPressed() {
        game.Pause();
    }

    public void MapButtonPressed() {
        game.ShowMap();
    }

    public void MapBackButtonPressed() {
        game.HideMap();
    }
}
