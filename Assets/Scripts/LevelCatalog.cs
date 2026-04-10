using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BusAway
{

[CreateAssetMenu(fileName = "LevelCatalog", menuName = "ScriptableObjects/LevelCatalog", order = 2)]
[System.Serializable]
public class LevelCatalog : ScriptableObject
{
    public List<GameDataSO> gameLevels;

#if UNITY_EDITOR
    void SaveGameData()
    {
        AssetDatabase.SaveAssets();
    }
#endif
}
}