using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class MESDK : EditorWindow
{
    const string Version = "MateSDK X4.0.0";
    const string BannerGuid = "8d2984d6103db014581bbec2ece9ea30";
    internal static readonly Color Highlight = new(.95f, .22f, .49f, .36f);
    internal static readonly Color Tint = new(.95f, .22f, .49f, .12f);
    [SerializeField] internal MEModelSetup setup = new();
    [SerializeField] internal MEDanceExporter dance = new();
    [SerializeField] internal MEVoiceExporter voice = new();
    [SerializeField] internal MEAnimationExporter animations = new();
    [SerializeField] internal MEStageExporter stage = new();
    static readonly string[] tabs = { "ME Mod", "ME Model", "ME Dance", "ME Voice Pack", "ME Animation Pack", "ME Stage Life" };
    ModExporterWindow mod;
    Texture2D banner;
    MEExpressionEditor mapper;
    [SerializeField] int tab = 1;
    Vector2 scroll;
    string notice;
    bool failed;

    [MenuItem("MateEngine/ME SDK")]
    public static void ShowWindow() => Open(null);

    internal static MESDK Open(GameObject model)
    {
        var window = GetWindow<MESDK>(Version);
        window.tab = 1;
        if (model) window.Select(model);
        window.Show();
        return window;
    }

    void OnEnable()
    {
        titleContent = new GUIContent(Version);
        minSize = new Vector2(300, 380);
        banner = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(BannerGuid));
    }

    void OnDisable()
    {
        mapper?.Dispose();
        mapper = null;
        if (mod) DestroyImmediate(mod);
    }

    void OnFocus()
    {
        if (tab == 5) stage?.Refresh();
        if (setup != null && setup.source) setup.RefreshVrm();
    }

    internal void Select(GameObject model)
    {
        mapper?.Dispose();
        mapper = null;
        setup.Select(model);
        notice = null;
        scroll = Vector2.zero;
    }

    internal void OpenMapper()
    {
        mapper = new MEExpressionEditor(setup);
        notice = null;
    }

    internal void CloseMapper()
    {
        mapper?.Dispose();
        mapper = null;
        Repaint();
        GUIUtility.ExitGUI();
    }

    void Run(Action action)
    {
        try
        {
            failed = false;
            action();
        }
        catch (ExitGUIException) { throw; }
        catch (Exception ex)
        {
            notice = ex.Message;
            failed = true;
            Debug.LogException(ex);
        }
    }

    void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Return to Edit Mode to use MateSDK.", MessageType.Info);
            return;
        }
        if (mapper != null)
        {
            if (!setup.source || setup.RigIssue() != null) CloseMapper();
            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(14, 14, 12, 12) }))
                mapper.Draw(this);
            return;
        }

        if (banner)
        {
            float height = Mathf.Min(position.width * .25f, 228);
            var area = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(area, new Color(.20f, .055f, .17f));
            GUI.DrawTexture(area, banner, ScaleMode.ScaleToFit);
        }
        DrawTabs();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var labelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * .28f, 104, 160);
        try
        {
            using var content = new EditorGUILayout.VerticalScope(new GUIStyle
            {
                padding = new RectOffset(Inset, Inset, 12, 14)
            });
            switch (tab)
            {
                case 0:
                    if (!mod) mod = CreateInstance<ModExporterWindow>();
                    mod.DrawStandardModGUI();
                    break;
                case 1: DrawModel(); break;
                case 2: dance.Draw(this); break;
                case 3: voice.Draw(this); break;
                case 4: animations.Draw(this); break;
                case 5: stage.Draw(this); break;
            }
            if (!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice, failed ? MessageType.Error : MessageType.Info);
        }
        finally
        {
            EditorGUIUtility.labelWidth = labelWidth;
            EditorGUILayout.EndScrollView();
        }
    }

    int Inset => position.width < 500 ? 12 : 18;
    internal bool Compact => position.width < 500;

    void DrawTabs()
    {
        var style = new GUIStyle(EditorStyles.boldLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(),
            margin = new RectOffset()
        };
        float Width(int i) => Mathf.Ceil(style.CalcSize(new GUIContent(tabs[i])).x) + 14;
        float room = position.width - 2 * Inset;
        var rows = room >= Enumerable.Range(0, tabs.Length).Sum(Width) ? new[] { 6 } :
            room >= Mathf.Max(Width(0) + Width(1) + Width(2), Width(3) + Width(4) + Width(5)) ? new[] { 3, 3 } :
            room >= Mathf.Max(Width(0) + Width(1), Width(2) + Width(3), Width(4) + Width(5)) ? new[] { 2, 2, 2 } :
            new[] { 1, 1, 1, 1, 1, 1 };
        float height = Mathf.Max(30, EditorGUIUtility.singleLineHeight + 12);
        var bar = GUILayoutUtility.GetRect(0, height * rows.Length, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(bar, new Color(0, 0, 0, .13f));
        int i = 0;
        for (int row = 0; row < rows.Length; row++)
        {
            int count = rows[row];
            float extra = (bar.width - 2 * Inset - Enumerable.Range(i, count).Sum(Width)) / count;
            float x = bar.x + Inset;
            for (int col = 0; col < count; ++col, ++i)
            {
                var rect = new Rect(x, bar.y + row * height, Width(i) + extra, height);
                x += rect.width;
                if (tab == i)
                {
                    EditorGUI.DrawRect(rect, Tint);
                    EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 3, rect.width, 3), new Color(1, .34f, .61f));
                }
                if (!GUI.Button(rect, tabs[i], style)) continue;
                notice = null;
                tab = i;
                scroll = Vector2.zero;
                GUIUtility.ExitGUI();
            }
        }
    }

    internal IDisposable DetailsPanel()
    {
        if (Compact) return new EditorGUILayout.VerticalScope(Panel);
        return new EditorGUILayout.HorizontalScope(Panel);
    }

    internal Texture2D ImageField(string label, Texture2D texture)
    {
        if (Compact)
        {
            var rect = EditorGUILayout.GetControlRect(false, 60);
            rect = EditorGUI.PrefixLabel(rect, new GUIContent(label));
            rect.width = Mathf.Min(rect.width, 60);
            return (Texture2D)EditorGUI.ObjectField(rect, texture, typeof(Texture2D), false);
        }
        GUILayout.Space(16);
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(102)))
        {
            GUILayout.Label(label, EditorStyles.boldLabel);
            return (Texture2D)EditorGUILayout.ObjectField(texture, typeof(Texture2D), false, GUILayout.Width(102), GUILayout.Height(102));
        }
    }

    internal static GUIStyle Panel => new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(14, 14, 10, 12) };

    internal static void Heading(string label)
    {
        GUILayout.Label(label, new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 }, GUILayout.Height(23));
        GUILayout.Space(4);
    }

    static bool ActionButton(string text)
    {
        var rect = EditorGUILayout.GetControlRect(false, 36);
        var color = GUI.enabled ? new Color(.77f, .095f, .344f) : new Color(.43f, .36f, .4f, .45f);
        if (GUI.enabled && rect.Contains(Event.current.mousePosition)) color = new Color(.91f, .14f, .43f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 7);
        var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
        style.normal.textColor = style.hover.textColor = style.active.textColor = Color.white;
        return GUI.Button(rect, text, style);
    }

    void DrawPhysics()
    {
        var scan = setup.Physics;
        if (!scan.Detected && scan.missing == 0 && scan.native == 0) return;
        GUILayout.Space(9);
        using (new EditorGUILayout.VerticalScope(Panel))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Heading("Avatar physics");
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Rescan", GUILayout.Width(68)))
                {
                    setup.ScanPhysics();
                    GUIUtility.ExitGUI();
                }
            }
            if (scan.native > 0) GUILayout.Label($"{scan.native} ME Physic Bones already on this model.", EditorStyles.wordWrappedLabel);
            if (scan.Detected)
            {
                GUILayout.Label($"{scan.bones} VRChat PhysBones   ·   {scan.colliders} colliders" +
                    (scan.recovered > 0 ? $"   ·   {scan.recovered} read from saved data" : ""), EditorStyles.wordWrappedLabel);
                GUILayout.Space(5);
                if (setup.physicsChoice == MEPhysicConversion.Choice.Ask)
                {
                    GUILayout.Label("Convert to native ME physics on a copy? Your original stays unchanged.", EditorStyles.wordWrappedLabel);
                    using (position.width < 345 ? (IDisposable)new EditorGUILayout.VerticalScope() : new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Convert VRChat PhysBones", GUILayout.Height(26))) setup.physicsChoice = MEPhysicConversion.Choice.Convert;
                        if (GUILayout.Button("Skip", GUILayout.Width(50), GUILayout.Height(26))) setup.physicsChoice = MEPhysicConversion.Choice.Skip;
                    }
                }
                else
                {
                    bool convert = setup.physicsChoice == MEPhysicConversion.Choice.Convert;
                    GUILayout.Label(convert ? "ME physics will be created during export. To edit it first, save a new prefab." :
                        "VRChat physics will be omitted from this export.", EditorStyles.wordWrappedLabel);
                    using (position.width < 345 ? (IDisposable)new EditorGUILayout.VerticalScope() : new EditorGUILayout.HorizontalScope())
                    {
                        if (convert && GUILayout.Button("Save editable prefab", GUILayout.Height(25)))
                        {
                            Run(SaveConvertedPrefab);
                            GUIUtility.ExitGUI();
                        }
                        if (GUILayout.Button("Change", GUILayout.Width(73), GUILayout.Height(25))) setup.physicsChoice = MEPhysicConversion.Choice.Ask;
                    }
                }
            }
            if (scan.missing > scan.recovered)
                EditorGUILayout.HelpBox($"{scan.missing - scan.recovered} other missing scripts will be removed from the copy. For missing physics, use the saved text prefab or install the Avatar SDK.", MessageType.Warning);
        }
    }

    void SaveConvertedPrefab()
    {
        string path = EditorUtility.SaveFilePanelInProject("Save converted ME model", setup.source.name + " ME", "prefab", "Choose a new file in Assets.");
        if (string.IsNullOrEmpty(path)) return;
        bool skip = setup.skipExpressions;
        Select(MEModelExporter.EditableCopy(setup, path));
        setup.skipExpressions = skip;
        notice = "Editing " + path;
    }

    void DrawModel()
    {
        var box = Panel;
        using (DetailsPanel())
        {
            using (new EditorGUILayout.VerticalScope())
            {
                Heading("Model details");
                var width = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 105;
                EditorGUI.BeginChangeCheck();
                var source = (GameObject)EditorGUILayout.ObjectField("Your Model", setup.source, typeof(GameObject), true, GUILayout.Height(21));
                if (EditorGUI.EndChangeCheck())
                {
                    if (source != setup.source) Select(source);
                    GUIUtility.ExitGUI();
                }
                GUILayout.Space(5);
                setup.title = EditorGUILayout.TextField("Model Name", setup.title, GUILayout.Height(21));
                GUILayout.Space(5);
                setup.author = EditorGUILayout.TextField("Model Author", setup.author, GUILayout.Height(21));
                EditorGUIUtility.labelWidth = width;
                GUILayout.Space(5);
                GUILayout.Label("Model Image is optional. Exports up to 512 px and under 2 MB.", EditorStyles.wordWrappedMiniLabel);
            }
            setup.image = ImageField("Model Image", setup.image);
        }
        if (setup.usesPlatformTools)
            EditorGUILayout.HelpBox("Bake VRChat outfits and constraints first. Use ME Clothes for toggles. VRChat scripts are excluded from the copy.", MessageType.Info);
        if (setup.RigIssue() == null) DrawPhysics();
        GUILayout.Space(9);
        string issue = setup.Issue();
        using (new EditorGUILayout.VerticalScope(box))
        {
            Heading("Facial expressions");
            if (setup.RigIssue() == null)
            {
                int count = setup.bindings.Select(b => b.expression).Distinct().Count();
                if (count != 0 || setup.hasVrm)
                {
                    string summary = count == 0 ? "VRM expressions detected" : $"{count} / 17 expressions assigned   ·   {setup.bindings.Count} shapes";
                    if (count > 0 && setup.hasVrm) summary += "   ·   VRM detected";
                    GUILayout.Label(summary, EditorStyles.wordWrappedLabel);
                }
                if (issue != null && issue != setup.Physics.Issue(setup.physicsChoice)) EditorGUILayout.HelpBox(issue, MessageType.Warning);
                GUILayout.Space(6);
                using (Compact ? (IDisposable)new EditorGUILayout.VerticalScope() : new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(count > 0 ? "Edit Blendshapes" : "Add Blendshapes", GUILayout.Height(27), GUILayout.Width(158)))
                    {
                        Run(OpenMapper);
                        GUIUtility.ExitGUI();
                    }
                    if (count == 0 && !setup.hasVrm)
                        setup.skipExpressions = GUILayout.Toggle(setup.skipExpressions, "Export without facial expressions", GUILayout.Height(27));
                }
            }
            else EditorGUILayout.HelpBox(issue, setup.source ? MessageType.Warning : MessageType.Info);
        }
        GUILayout.Space(10);
        const string ready = "Ready to export as .ME model";
        if (Compact && issue == null) GUILayout.Label(ready, EditorStyles.boldLabel, GUILayout.Height(22));
        using (new EditorGUILayout.HorizontalScope())
        {
            if (!Compact)
            {
                if (issue == null) GUILayout.Label(ready, EditorStyles.boldLabel, GUILayout.Height(24));
                GUILayout.FlexibleSpace();
            }
            using (new EditorGUI.DisabledScope(!setup.source))
                if (GUILayout.Button("Reload setup", GUILayout.Height(24))) Select(setup.source);
            using (new EditorGUI.DisabledScope(setup.RigIssue() != null))
            {
                if (GUILayout.Button("Save setup", GUILayout.Height(24)))
                    Run(() => { setup.Save(); notice = "Setup saved locally for this model in UserSettings/MateSDK."; });
            }
        }
        ExportButton(issue, "Export .ME Model", setup.title, path => MEModelExporter.Export(setup, path), false);
    }

    internal static string ChooseFile(string title)
    {
        string filename = string.Join("_", title.Trim().Split(Path.GetInvalidFileNameChars()));
        return EditorUtility.SaveFilePanel("Export .ME", "", filename, "me");
    }

    internal void ExportButton(string issue, string label, string title, Action<string> export, bool showIssue = true)
    {
        GUILayout.Space(8);
        if (showIssue && issue != null) EditorGUILayout.HelpBox(issue, MessageType.Info);
        using (new EditorGUI.DisabledScope(issue != null || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
        {
            if (!ActionButton(label)) return;
            Run(() =>
            {
                var path = ChooseFile(title);
                if (string.IsNullOrEmpty(path)) return;
                export(path);
                notice = "Exported " + path;
                EditorUtility.RevealInFinder(path);
            });
        }
    }
}
