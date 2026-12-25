using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MEClothes))]
public class MEClothesMenu : MonoBehaviour
{
    [Serializable]
    public class Shape
    {
        public SkinnedMeshRenderer renderer;
        public string name;
        public float on;
        public float off;
    }

    [Serializable]
    public class Rule
    {
        public GameObject target;
        public string tags;
        public string exclusiveTags;
        public Shape[] shapes = Array.Empty<Shape>();
    }

    public Rule[] rules = Array.Empty<Rule>();

    private static bool Matches(string selector, string tags)
    {
        if (string.IsNullOrWhiteSpace(selector) || string.IsNullOrWhiteSpace(tags)) return false;
        foreach (var tag in tags.Split(','))
            foreach (var key in selector.Split(','))
                if (!string.IsNullOrWhiteSpace(key) && string.Equals(key.Trim(), tag.Trim(), StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }

    private static bool Contains(MEClothes.OutfitEntry entry, Rule rule)
    {
        return entry?.gameObjects != null && rule != null && rule.target && Array.IndexOf(entry.gameObjects, rule.target) >= 0;
    }

    public void Exclude(MEClothes.OutfitEntry selected, MEClothes.OutfitEntry[] entries)
    {
        if (rules == null) return;
        foreach (var trigger in rules)
        {
            if (!Contains(selected, trigger)) continue;
            foreach (var rule in rules)
            {
                if (rule == null || rule == trigger || !Matches(trigger.exclusiveTags, rule.tags)) continue;
                foreach (var entry in entries)
                    if (entry != selected && Contains(entry, rule))
                        foreach (var target in entry.gameObjects)
                            if (target) target.SetActive(false);
            }
        }
    }

    public void ApplyShapes()
    {
        if (rules == null) return;
        foreach (var rule in rules)
        {
            if (rule == null || !rule.target || rule.shapes == null) continue;
            foreach (var shape in rule.shapes)
            {
                if (shape == null || !shape.renderer || !shape.renderer.sharedMesh || string.IsNullOrEmpty(shape.name)) continue;
                int index = shape.renderer.sharedMesh.GetBlendShapeIndex(shape.name);
                if (index >= 0) shape.renderer.SetBlendShapeWeight(index, rule.target.activeSelf ? shape.on : shape.off);
            }
        }
    }
}
