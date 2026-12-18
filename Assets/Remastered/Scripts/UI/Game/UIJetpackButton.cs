using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UIJetpackButton : UIAttachmentButton {

    public Text countText;
    int count;

    Koboto targetKoboto;

    public override void Init(UIGame uiGame)
    {
        base.Init(uiGame);
        Koboto.Events.AddListener(KEventEnum.Selected, OnKobotoSelect);
        Koboto.Events.AddListener(KEventEnum.FiredJetpack, OnKobotoJetpackEvent);
        Koboto.Events.AddListener(KEventEnum.PickedUpJetpack, OnKobotoJetpackEvent);
    }

    protected override void OnClick()
    {
        if (uiGame == null)
        {
            return;
        }
        uiGame.JetpackButtonPressed(this);
        Debug.Log("Jet pack button pressed");
    }

    void OnKobotoSelect(Koboto koboto)
    {
        targetKoboto = koboto;
        UpdateCount();
    }

    void OnKobotoJetpackEvent(Koboto koboto)
    {
        if (koboto == targetKoboto)
        {
            UpdateCount();
        }
    }

    void UpdateCount()
    {
        count = 0;
        if (targetKoboto != null)
        {
            var jetpack = targetKoboto.GetAttachment<AttachmentJetpack>(EAttachmentType.Jetpack);
            if (jetpack != null)
            {
                count = jetpack.count;
            }
        }

        if (countText != null) {
            countText.text = count.ToString();
        } else {
            ShowToolsLeft(count);
        }


        if (button != null) {
            button.image.color = count>0? Color.white : new Color(1.0f, 1.0f, 1.0f, 0.5f);
        }

    }
}
