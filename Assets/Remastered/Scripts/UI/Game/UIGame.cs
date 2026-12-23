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
    // ends above the right magnet. They shrink only when a level's tools would not fit there (four
    // tools on a phone with the browser's bars showing).
    const float toolSize = 150f;
    const float toolGap = 16f; // above the magnet
    static readonly Vector2 toolInset = new Vector2(64f, 40f); // from the right and the top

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

    // The bottom of the lowest tool button, from the bottom of the screen.
    public float ToolsBottom { get; private set; }

    void FitAttachmentButtons() {
        if (attachmentButtons == null) return;
        int shown = 0;
        foreach (var button in attachmentButtons.Values) {
            if (button.gameObject.activeSelf) shown++;
        }
        float below = MagnetControls.RestingTop + toolGap;
        float room = root.rect.height - toolInset.y - below;
        float size = Mathf.Max(0f, Mathf.Min(toolSize, room / Mathf.Max(1, shown)));
        ToolsBottom = root.rect.height - toolInset.y - size * shown;
        attachmentButtonParent.anchoredPosition = -toolInset;
        attachmentButtonParent.sizeDelta = new Vector2(size, -toolInset.y - below);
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
