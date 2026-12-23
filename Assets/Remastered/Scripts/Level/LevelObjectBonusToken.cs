using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LevelObjectBonusToken : LevelObjectBase {

    static Material defaultMaterial;
    static Material ghostMaterial;

    // Assigned at level start by position (left to right), so tokens never need numbering by hand.
    // Scenes may still hold an old hand-set "index" value; it is ignored.
    [System.NonSerialized]
    public int index = -1;

    bool alreadyCollected;
    bool collected;
    MeshRenderer[] renderers;

    protected override void DidEnterGameState(EGameState gameState, EGameState fromState)
    {
        base.DidEnterGameState(gameState, fromState);
        if (gameState == EGameState.Intro || (gameState == EGameState.Play && fromState == EGameState.Lost))
        {
            if (defaultMaterial == null)
            {
                defaultMaterial = Resources.Load<Material>("Materials/tokenDefault");
            }
            if (ghostMaterial == null)
            {
                ghostMaterial = Resources.Load<Material>("Materials/tokenFade");
            }
            if (renderers == null)
            {
                renderers = GetComponentsInChildren<MeshRenderer>();
            }
            
            LoadCollectedState();
            
        }
        else if (gameState == EGameState.Won)
        {
            if (collected && !alreadyCollected)
            {
                GameEvents.Trigger<BonusTokenData>(EGameEvent.CollectedBonusToken, new BonusTokenData { worldNumber = worldNumber, levelNumber = levelNumber, index = index });
            }
        }
    }

    void LoadCollectedState()
    {
        if (index < 0)
        {
            index = PositionIndex();
        }
        alreadyCollected = false;
        if (ProgressManager.instance != null)
        {
            alreadyCollected = ProgressManager.instance.GetBonusTokenCollected(ProgressManager.CurrentWorldNumber, ProgressManager.CurrentLevelNumber, index);
        }

        SetCollected(alreadyCollected);
    }

    // This token's place among the level's tokens, ordered by x, then y, then name.
    int PositionIndex()
    {
        Vector3 p = transform.position;
        int rank = 0;
        foreach (var other in FindObjectsByType<LevelObjectBonusToken>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (other == this || other.gameObject.scene != gameObject.scene)
            {
                continue;
            }
            Vector3 q = other.transform.position;
            if (q.x < p.x || (q.x == p.x && (q.y < p.y || (q.y == p.y && string.CompareOrdinal(other.name, name) < 0))))
            {
                rank++;
            }
        }
        return rank;
    }

    void SetCollected(bool state)
    {
        collected = state;
        if (collected)
        {
            foreach(var renderer in renderers)
            {
                renderer.sharedMaterial = ghostMaterial;
            }
        }
        else
        {
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterial = defaultMaterial;
            }
        }
    }

    protected override void OnKobotoEnter(Koboto koboto)
    {
        base.OnKobotoEnter(koboto);
        if (!collected)
        {
            var sound = GetComponent<AudioSource>();
            if (sound != null) sound.Play();
        }
        SetCollected(true);
    }

}

public class BonusTokenData 
{
    public int worldNumber;
    public int levelNumber;
    public int index;
}
