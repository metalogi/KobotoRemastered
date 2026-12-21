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
    // Colour the world's level cameras clear to, behind everything (World 3's levels have no
    // skybox, so this is their sky). Alpha 0: the levels keep their cameras' own colour.
    public Color levelBackground;

    public List<LevelData> levelData;
}

[System.Serializable]
public class LevelData
{
    public string levelUID;
    public string displayName;
    public string scenePath;
    public bool live;
}


