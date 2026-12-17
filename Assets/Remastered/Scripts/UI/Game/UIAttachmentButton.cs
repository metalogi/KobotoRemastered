using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent (typeof(Button))]
public class UIAttachmentButton : MonoBehaviour {

    public EAttachmentType attachmentType;
    protected Button button;
    protected UIGame uiGame;
   

    Text limitText;

    public virtual void Init(UIGame uiGame) {
        this.uiGame = uiGame;
    }

    // Shows the number left in the corner of the button; a negative number hides it (unlimited).
    public void ShowToolsLeft(int left) {
        if (left < 0) {
            if (limitText != null) limitText.gameObject.SetActive(false);
            return;
        }
        if (limitText == null) {
            var obj = new GameObject("ToolsLeft", typeof(RectTransform));
            var rt = (RectTransform)obj.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(40f, 30f);
            rt.anchoredPosition = Vector2.zero;
            limitText = obj.AddComponent<Text>();
            limitText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            limitText.fontSize = 22;
            limitText.fontStyle = FontStyle.Bold;
            limitText.alignment = TextAnchor.LowerRight;
            limitText.color = Color.white;
            limitText.raycastTarget = false;
            obj.AddComponent<Outline>();
        }
        limitText.gameObject.SetActive(true);
        limitText.text = left.ToString();
    }

    public void OnEnable() {
        if (button == null) {
            button = GetComponent<Button> ();
        }

        button.onClick.AddListener(OnClick);
    }

    public void OnDisable() {
        button.onClick.RemoveListener(OnClick);
    }


    public void Show(bool show) {
        gameObject.SetActive (show);
    }


    protected virtual void OnClick() {
        if (uiGame == null) {
            return;
        }
        uiGame.AttachmentButtonPressed(this, attachmentType);

    }

  
        
}
