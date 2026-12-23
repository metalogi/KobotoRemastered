using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class LevelSelector : MonoBehaviour {

    public Animator cardAnimator;
    public Animator houseAnimator;
    public GameObject arrow;
    public Text levelTitle;
    public Button playButton;
    public CanvasGroup selectorButtonGroup;
    [Tooltip("Shown on the card for each of the level's bonus tokens the player has.")]
    public Texture tokenCollected;
    [Tooltip("Shown, half transparent, for each one still to find.")]
    public Texture tokenMissing;

    private int levelNumber ;

    private WorldMap worldMap;

    bool showingCard;

    public void Setup(WorldMap worldMap, int levelNumber, bool unlocked, bool selected) {
        if (!unlocked) {
            gameObject.SetActive (false);
            return;
        }
        this.worldMap = worldMap;
        this.levelNumber = levelNumber;
        playButton.onClick.AddListener(PlayLevel);
        levelTitle.text = "Level " + levelNumber.ToString();

    }

    // A row of icons on the card under its title, one for each bonus token in the level, left to
    // right as they stand in it: solid if collected, grey and see-through if not.
    public void ShowTokens(LevelProgress progress) {
        const float size = 0.85f, spacing = 1.05f, fromTop = 1.8f;
        int count = progress != null ? progress.bonusTokenCount : 0;
        for (int i = 0; i < count; i++) {
            bool collected = i < progress.bonusTokens.Length && progress.bonusTokens[i];
            var icon = new GameObject("Token" + (i + 1), typeof(RectTransform)).AddComponent<RawImage>();
            icon.gameObject.layer = cardAnimator.gameObject.layer;
            icon.transform.SetParent(cardAnimator.transform, false);
            icon.texture = collected ? tokenCollected : tokenMissing;
            icon.color = collected ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            icon.raycastTarget = false;
            MenuParts.Place(icon.rectTransform, new Vector2(0.5f, 1f),
                new Vector2((i - (count - 1) * 0.5f) * spacing, -fromTop), new Vector2(size, size));
        }
    }

    public void Show(bool show) {
        showingCard = show;
        Debug.Log("Showing card " + levelNumber + " " + show);
        cardAnimator.SetBool("Visible", show);

        if (!show) {
            houseAnimator.SetTrigger("Normal");
        }

        //selectorButtonGroup.interactable = selectorButtonGroup.blocksRaycasts = !show;

    }

    public void PlayLevel() {

        worldMap.PlayLevel(levelNumber);
    }

    public void OnSelect() {

        if (showingCard) {
            PlayLevel();
            
        } else {
            Debug.Log("Level selector " + levelNumber);
            worldMap.SelectLevel(this);
        }

    }

    public void Highlight(bool highlighted) {
        arrow.SetActive (highlighted);
    }
        


}
