using UnityEditor;
using UnityEngine;

namespace BusAway.EditorTools
{

public static class ResetSaveEditorForStajyer
{
    [MenuItem("Tools/Bus Away/Reset All Save", false, 100)]
    public static void ResetAllSave()
    {
        PlayerPrefs.DeleteAll();
    }
}
}