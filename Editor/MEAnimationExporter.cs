using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Serializable]
internal sealed class MEAnimationExporter
{
    public string title;
    public string author;
    public Texture2D cover;
    public List<MEAnimationPack.Replacement> replacements = new();
    [SerializeField] List<string> expanded = new();
    [SerializeField] string query = "";
    [SerializeField] bool assignedOnly;

    internal void Assign(string id, AnimationClip clip)
    {
        replacements.RemoveAll(r => r.slot == id);
        if (clip) replacements.Add(new MEAnimationPack.Replacement { slot = id, clip = clip });
    }

    static bool Matches(MEAnimationCatalog.Slot slot, string[] words)
    {
        if (words.Length == 0) return true;
        var text = slot.group + " " + slot.label;
        foreach (var word in words)
        {
            if (int.TryParse(word, out var number))
            {
                if (!slot.label.EndsWith(" " + number.ToString("00"), StringComparison.Ordinal)) return false;
            }
            else if (word.Equals("male", StringComparison.OrdinalIgnoreCase))
            {
                if (!text.StartsWith("Male ", StringComparison.Ordinal)) return false;
            }
            else if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0 &&
                     slot.original.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
        }
        return true;
    }

    internal string Issue()
    {
        var catalog = MEAnimationCatalog.Load();
        if (catalog?.slots == null || catalog.slots.Length == 0) return "Reimport the SDK to restore the V3 slot list.";
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(author)) return "Enter the pack name and author.";
        if (replacements.Count == 0) return "Assign at least one animation.";
        foreach (var item in replacements)
        {
            var slot = Array.Find(catalog.slots, s => s.id == item.slot);
            if (slot == null) return "Remove assignments for slots that no longer exist.";
            if (!item.clip || item.clip.legacy || item.clip.length <= 0 || !EditorUtility.IsPersistent(item.clip))
                return $"Choose a non-legacy animation asset with a duration for {slot.group} / {slot.label}.";
        }
        return null;
    }

    internal void Draw(MESDK owner)
    {
        using (owner.DetailsPanel())
        {
            using (new EditorGUILayout.VerticalScope())
            {
                MESDK.Heading("Animation pack");
                title = EditorGUILayout.TextField("Pack Name", title, GUILayout.Height(22));
                GUILayout.Space(5);
                author = EditorGUILayout.TextField("Pack Author", author, GUILayout.Height(22));
                GUILayout.Label("Optional image   ·   Scaled to 512 px maximum", EditorStyles.wordWrappedMiniLabel);
            }
            cover = owner.ImageField("Pack Image", cover);
        }

        var slots = MEAnimationCatalog.Load()?.slots;
        if (slots == null || slots.Length == 0)
        {
            EditorGUILayout.HelpBox(Issue(), MessageType.Error);
            return;
        }
        GUILayout.Space(8);
        using (new EditorGUILayout.VerticalScope(MESDK.Panel))
        {
            MESDK.Heading("V3 slots    ·    " + replacements.Count + " / " + slots.Length);
            GUILayout.Label("Empty slots keep their current animations. Hover over a slot to see its original clip.", EditorStyles.wordWrappedMiniLabel);
            GUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                query = EditorGUILayout.TextField(query ?? "", EditorStyles.toolbarSearchField, GUILayout.MinWidth(45));
                assignedOnly = GUILayout.Toggle(assignedOnly, "Assigned only", EditorStyles.miniButton, GUILayout.Width(96));
            }
        }
        var assigned = replacements.ToDictionary(r => r.slot, r => r.clip);
        var words = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        bool filter = words.Length > 0 || assignedOnly;
        bool any = false;
        foreach (var group in slots.GroupBy(s => s.group))
        {
            var matches = group.Where(s => (!assignedOnly || assigned.ContainsKey(s.id)) && Matches(s, words)).ToArray();
            if (matches.Length == 0) continue;
            any = true;
            GUILayout.Space(4);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool open = filter || expanded.Contains(group.Key);
                var header = EditorGUILayout.GetControlRect(false, 26);
                int count = group.Count(s => assigned.ContainsKey(s.id));
                if (count > 0) EditorGUI.DrawRect(header, MESDK.Tint);
                header.xMin += 14;
                header.xMax -= 8;
                var text = group.Key + "    " + count + " / " + group.Count();
                if (filter) EditorGUI.LabelField(header, text, EditorStyles.boldLabel);
                else if (EditorGUI.Foldout(header, open, text, true, EditorStyles.foldout) != open)
                {
                    if (open) expanded.Remove(group.Key);
                    else expanded.Add(group.Key);
                }
                if (!open) continue;
                foreach (var slot in matches)
                {
                    assigned.TryGetValue(slot.id, out var current);
                    var row = EditorGUILayout.GetControlRect(false, 23);
                    row.xMin += 8;
                    row.xMax -= 8;
                    float label = Mathf.Min(row.width * .49f, 182);
                    var caption = new GUIContent(slot.label, slot.label + "\n" + slot.original);
                    EditorGUI.LabelField(new Rect(row.x, row.y, label, row.height), caption);
                    row.xMin += label;
                    EditorGUI.BeginChangeCheck();
                    var clip = (AnimationClip)EditorGUI.ObjectField(row, current, typeof(AnimationClip), false);
                    if (EditorGUI.EndChangeCheck()) Assign(slot.id, clip);
                    if (slot.original == "CUSTOM_DANCE" && current)
                        EditorGUILayout.HelpBox("The music player temporarily replaces this clip during playback.", MessageType.Info);
                }
            }
        }
        if (!any) EditorGUILayout.HelpBox("No slots match this filter.", MessageType.Info);
        foreach (var entry in replacements.Where(r => !slots.Any(s => s.id == r.slot)).ToArray())
        {
            GUILayout.Label("Unavailable slot  ·  " + (entry.clip ? entry.clip.name : entry.slot), EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Remove unavailable assignment")) replacements.Remove(entry);
        }
        owner.ExportButton(Issue(), "Export .ME Animation Pack", title, Export);
    }

    internal void Export(string path)
    {
        string issue = Issue();
        if (issue != null) throw new InvalidOperationException(issue);
        using var build = new MEPackageBuild(path);
        if (cover)
        {
            var image = MEModelExporter.Thumbnail(cover);
            try { build.Cover("thumb.png", image.EncodeToPNG()); }
            finally { Object.DestroyImmediate(image); }
        }
        var root = new GameObject("ME Animation Pack");
        root.SetActive(false);
        string prefab;
        try
        {
            root.AddComponent<MEAnimationPack>().replacements = replacements.ToArray();
            prefab = build.SavePrefab(root, Path.GetFileNameWithoutExtension(path));
        }
        finally { Object.DestroyImmediate(root); }
        build.Mod(prefab, title.Trim(), author.Trim(), "Animation");
    }
}
