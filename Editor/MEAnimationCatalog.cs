using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[Serializable]
internal sealed class MEAnimationCatalog
{
    [Serializable]
    internal sealed class Slot
    {
        public string id;
        public string group;
        public string label;
        public string original;
    }

    public Slot[] slots;
    static MEAnimationCatalog current;
    static TextAsset asset;

    internal static MEAnimationCatalog Load()
    {
        if (current != null && asset) return current;
        var editor = Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath("c87846c076243dc4193fcff5b2f07d26"));
        if (string.IsNullOrEmpty(editor)) return null;
        var path = editor.Replace('\\', '/') + "/V3Slots.json";
        asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        current = asset ? JsonUtility.FromJson<MEAnimationCatalog>(asset.text) : null;
        return current;
    }

    internal static void Invalidate() => current = null;
}
