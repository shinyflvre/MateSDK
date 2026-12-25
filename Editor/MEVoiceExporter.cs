using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Serializable]
internal sealed class MEVoiceExporter
{
    public string title;
    public string author;
    public List<AudioClip> dragStartClip = new();
    public List<AudioClip> dragStopClip = new();

    public List<MEVoicePack.PetRegionOverride> petRegionOverrides = new();

    public AudioClip bubbleEnableClip;
    public AudioClip bubbleDisableClip;

    public AudioClip randomStreamClip;

    public List<AudioClip> bigScreenAlarmClips = new();
    public AudioClip bigScreenStreamClip;

    public AudioClip chatBotStreamClip;

    public AudioClip minecraftStreamClip;

    public List<AudioClip> menuStartupClips = new();
    public List<AudioClip> menuOpenClips = new();
    public List<AudioClip> menuCloseClips = new();
    public List<AudioClip> menuButtonClips = new();
    public List<AudioClip> menuToggleClips = new();
    public List<AudioClip> menuSliderClips = new();
    public List<AudioClip> menuDropdownClips = new();

    public bool applyOnEnable = true;
    public bool revertOnDisable = true;
    public bool autoWatchForNewHandlers = true;
    public bool autoBindAnimator = true;
    public bool fixEmptyStateWhitelist = true;
    [Range(0.1f, 5f)] public float watchInterval = 0.5f;


    static readonly string[] sections = { "Drag & reactions", "Events & streams", "Menu sounds", "Options" };
    static readonly string[] regions = { "Head", "Intimate Down", "Left Hand Smile", "Right Hand Smile" };
    int section;

    internal void Draw(MESDK owner)
    {
        using (new EditorGUILayout.VerticalScope(MESDK.Panel))
        {
            MESDK.Heading("Voice pack");
            title = EditorGUILayout.TextField("Pack Name", title, GUILayout.Height(22));
            GUILayout.Space(5);
            author = EditorGUILayout.TextField("Pack Author", author, GUILayout.Height(22));
        }
        GUILayout.Space(9);
        int columns = owner.position.width >= 570 ? 4 : owner.position.width >= 310 ? 2 : 1;
        section = GUILayout.SelectionGrid(section, sections, columns, GUILayout.Height(26 * sections.Length / columns));
        using (new EditorGUILayout.VerticalScope(MESDK.Panel))
        using (var serialized = new SerializedObject(owner))
        {
            EditorGUIUtility.labelWidth = owner.position.width >= 360 ? 168 : 146;
            var root = serialized.FindProperty("voice");
            void Field(string name, string label) =>
                EditorGUILayout.PropertyField(root.FindPropertyRelative(name), new GUIContent(label), true);
            EditorGUI.indentLevel++;
            switch (section)
            {
                case 0:
                    Field(nameof(dragStartClip), "Drag start");
                    Field(nameof(dragStopClip), "Drag stop");
                    Field(nameof(petRegionOverrides), "Reaction sounds");
                    var grid = GUILayoutUtility.GetRect(0, 26 * regions.Length / columns, GUILayout.ExpandWidth(true));
                    float width = grid.width / columns;
                    for (int i = 0; i < regions.Length; i++)
                    {
                        var region = regions[i];
                        var rect = new Rect(grid.x + i % columns * width + 2, grid.y + i / columns * 26 + 2, width - 4, 22);
                        using var disabled = new EditorGUI.DisabledScope(petRegionOverrides.Any(r => r.regionName == region));
                        if (!GUI.Button(rect, "+ " + region, EditorStyles.miniButton)) continue;
                        serialized.ApplyModifiedProperties();
                        Undo.RecordObject(owner, "Add reaction");
                        petRegionOverrides.Add(new MEVoicePack.PetRegionOverride { regionName = region });
                        serialized.Update();
                        root.FindPropertyRelative(nameof(petRegionOverrides)).isExpanded = true;
                    }
                    break;
                case 1:
                    Field(nameof(bubbleEnableClip), "Macaroon appear");
                    Field(nameof(bubbleDisableClip), "Macaroon hide");
                    Field(nameof(randomStreamClip), "Event message");
                    Field(nameof(bigScreenAlarmClips), "Big Screen alarms");
                    Field(nameof(bigScreenStreamClip), "Big Screen stream");
                    Field(nameof(chatBotStreamClip), "Chatbot stream");
                    Field(nameof(minecraftStreamClip), "Minecraft stream");
                    break;
                case 2:
                    Field(nameof(menuStartupClips), "Startup");
                    Field(nameof(menuOpenClips), "Open");
                    Field(nameof(menuCloseClips), "Close");
                    Field(nameof(menuButtonClips), "Buttons");
                    Field(nameof(menuToggleClips), "Toggles");
                    Field(nameof(menuSliderClips), "Sliders");
                    Field(nameof(menuDropdownClips), "Dropdowns");
                    break;
                case 3:
                    Field(nameof(applyOnEnable), "Apply on enable");
                    Field(nameof(revertOnDisable), "Revert on disable");
                    Field(nameof(autoWatchForNewHandlers), "Watch handlers");
                    Field(nameof(autoBindAnimator), "Auto-bind Animator");
                    Field(nameof(fixEmptyStateWhitelist), "Fix whitelist");
                    Field(nameof(watchInterval), "Watch interval");
                    break;
            }
            EditorGUI.indentLevel--;
            serialized.ApplyModifiedProperties();
        }
        GUILayout.Label("Unassigned sounds keep their default clips.", EditorStyles.wordWrappedMiniLabel);
        owner.ExportButton(Issue(), "Export .ME Voice Pack", title, Export);
    }

    internal string Issue()
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(author)) return "Enter the pack name and author.";
        var lists = new[] { dragStartClip, dragStopClip, bigScreenAlarmClips, menuStartupClips, menuOpenClips,
            menuCloseClips, menuButtonClips, menuToggleClips, menuSliderClips, menuDropdownClips };
        bool any = bubbleEnableClip || bubbleDisableClip || randomStreamClip || bigScreenStreamClip || chatBotStreamClip || minecraftStreamClip;
        foreach (var list in lists)
        {
            if (list.Any(c => !c)) return "Remove empty audio slots or assign a clip.";
            any |= list.Count != 0;
        }
        foreach (var r in petRegionOverrides)
        {
            if (string.IsNullOrWhiteSpace(r.regionName) && r.fallbackRegionIndex < 0) return "Choose a reaction region.";
            if (r.voiceClips.Any(c => !c) || r.layeredClips.Any(c => !c)) return "Remove empty reaction slots or assign a clip.";
            any |= (r.overrideVoiceClips && r.voiceClips.Count != 0) || (r.overrideLayeredClips && r.layeredClips.Count != 0);
        }
        return any ? null : "Assign one or more sound clips.";
    }

    internal void Export(string path)
    {
        var issue = Issue();
        if (issue != null) throw new InvalidOperationException(issue);
        using var build = new MEPackageBuild(path);
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        var go = new GameObject(name);
        string prefab;
        try
        {
            var pack = go.AddComponent<MEVoicePack>();
            pack.dragStartClip = dragStartClip;
            pack.dragStopClip = dragStopClip;
            pack.petRegionOverrides = petRegionOverrides;
            pack.bubbleEnableClip = bubbleEnableClip;
            pack.bubbleDisableClip = bubbleDisableClip;
            pack.randomStreamClip = randomStreamClip;
            pack.bigScreenAlarmClips = bigScreenAlarmClips;
            pack.bigScreenStreamClip = bigScreenStreamClip;
            pack.chatBotStreamClip = chatBotStreamClip;
            pack.minecraftStreamClip = minecraftStreamClip;
            pack.menuStartupClips = menuStartupClips;
            pack.menuOpenClips = menuOpenClips;
            pack.menuCloseClips = menuCloseClips;
            pack.menuButtonClips = menuButtonClips;
            pack.menuToggleClips = menuToggleClips;
            pack.menuSliderClips = menuSliderClips;
            pack.menuDropdownClips = menuDropdownClips;
            pack.applyOnEnable = applyOnEnable;
            pack.revertOnDisable = revertOnDisable;
            pack.autoWatchForNewHandlers = autoWatchForNewHandlers;
            pack.autoBindAnimator = autoBindAnimator;
            pack.fixEmptyStateWhitelist = fixEmptyStateWhitelist;
            pack.watchInterval = watchInterval;
            prefab = build.SavePrefab(go, name);
        }
        finally { Object.DestroyImmediate(go); }
        build.Mod(prefab, title.Trim(), author.Trim(), "Sound");
    }
}
