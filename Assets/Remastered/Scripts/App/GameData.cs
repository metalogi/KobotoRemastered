using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu]
public class GameData : ScriptableObject {

    public List<WorldData> worldData;
}

[System.Serializable]
public class WorldData
{
    public string worldUID;
    public string displayName;
    public bool live;
    // Colour the cameras of the world's levels and map clear to, behind everything (they have no
    // skybox, so this is their sky). Alpha 0: the cameras keep their own colour.
    public Color levelBackground;
    [Tooltip("Point out the wheels button when the player keeps pushing a creature that cannot move (WheelHint).")]
    public bool wheelHint;

    public List<LevelData> levelData;
}

[System.Serializable]
public class LevelData
{
    public string levelUID;
    public string displayName;
    public string scenePath;
    public bool live;
    // How many bonus tokens the level's scene has, for the level cards. Kept up to date by
    // BonusTokenCounter whenever the scene is saved.
    public int bonusTokenCount;
}


