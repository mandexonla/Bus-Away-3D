using TMPro;
using UnityEngine;

namespace BusAway
{

public static class BusAwayWorldTextFactory
{
    public static TextMeshPro CreateText(string name, Transform parent, Vector3 localPosition, float fontSize, Color color)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(parent);
        textObject.transform.localPosition = localPosition;
        textObject.transform.localRotation = Quaternion.identity;
        textObject.transform.localScale = Vector3.one * 0.2f;
        textObject.AddComponent<BusAwayWorldBillboard>();

        var text = textObject.AddComponent<TextMeshPro>();
        text.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.text = string.Empty;
        text.enableAutoSizing = false;
        text.outlineWidth = 0.22f;
        text.outlineColor = new Color(0f, 0f, 0f, 0.55f);

        var renderer = text.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return text;
    }
}
}