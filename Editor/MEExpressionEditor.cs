using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal sealed class MEExpressionEditor : IDisposable
{
    readonly MEModelSetup setup;
    readonly MEFacePreview preview;
    readonly SkinnedMeshRenderer[] meshes;
    readonly string[] meshNames;
    readonly string[] labels = { "Blink", "Blink_L", "Blink_R", "Look Up", "Look Down", "Look Left", "Look Right", "Neutral", "A", "I", "U", "E", "O", "Joy", "Angry", "Sorrow", "Fun" };
    readonly List<(SkinnedMeshRenderer renderer, string name, int mesh)> shapes = new();
    readonly Dictionary<(SkinnedMeshRenderer, string), MEModel.Binding> active = new();
    readonly int[] counts = new int[17];
    Vector2 expressionScroll, shapeScroll;
    MEModel.Expression expression;
    int mesh;
    string query = "";
    float strength = 1;
    bool assignedOnly;

    internal MEExpressionEditor(MEModelSetup draft)
    {
        setup = draft;
        meshes = draft.source.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s => s.sharedMesh && s.sharedMesh.blendShapeCount > 0).ToArray();
        meshNames = new string[meshes.Length + 1];
        meshNames[0] = "All meshes";
        for (int i = 0; i < meshes.Length; i++)
        {
            var renderer = meshes[i];
            string path = AnimationUtility.CalculateTransformPath(renderer.transform, setup.source.transform);
            meshNames[i + 1] = (i + 1) + "   " + (path == "" ? renderer.name : path.Replace("/", "  ›  "));
            for (int j = 0; j < renderer.sharedMesh.blendShapeCount; j++)
                shapes.Add((renderer, renderer.sharedMesh.GetBlendShapeName(j), i + 1));
        }
        preview = new MEFacePreview(draft.source);
        Rebuild();
    }

    void Rebuild()
    {
        active.Clear();
        Array.Clear(counts, 0, counts.Length);
        foreach (var b in setup.bindings)
        {
            if ((uint)b.expression < counts.Length) counts[(int)b.expression]++;
            if (b.expression == expression && b.renderer) active[(b.renderer, b.shape)] = b;
        }
        preview.Pose(setup, expression, strength);
    }

    internal void Assign(SkinnedMeshRenderer renderer, string shape, float value)
    {
        if (!active.TryGetValue((renderer, shape), out var binding))
        {
            if (value <= 0) return;
            binding = new MEModel.Binding { expression = expression, renderer = renderer, shape = shape };
            setup.bindings.Add(binding);
        }
        if (value <= 0) setup.bindings.Remove(binding);
        else binding.weight = Mathf.Clamp(value, 0, 100);
        Rebuild();
    }

    internal void Select(MEModel.Expression next)
    {
        GUI.FocusControl(null);
        expression = next;
        shapeScroll = Vector2.zero;
        strength = 1;
        Rebuild();
    }

    internal void Draw(MESDK owner)
    {
        bool compact = owner.Compact;
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(compact ? "Expressions" : "Facial Expressions", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label(counts.Count(n => n > 0) + (compact ? " / 17" : " / 17 assigned"), EditorStyles.miniLabel);
            if (GUILayout.Button("Done", GUILayout.Width(90), GUILayout.Height(24))) owner.CloseMapper();
        }

        using (compact ? (IDisposable)new EditorGUILayout.VerticalScope() : new EditorGUILayout.HorizontalScope())
        {
            float left = compact ? owner.position.width - 28 : Mathf.Clamp(owner.position.width * .37f, 224, 375);
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(left)))
            {
                float height = compact ? Mathf.Clamp(owner.position.height * .33f, 92, 250) : Mathf.Clamp(owner.position.height * .35f, 174, left);
                var rect = GUILayoutUtility.GetRect(left, height, GUILayout.Width(left));
                preview.Draw(rect, owner);
                GUILayout.Label("Drag to orbit   ·   Shift to pan   ·   Scroll to zoom", new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter });
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Preview", EditorStyles.miniLabel, GUILayout.Width(46));
                    EditorGUI.BeginChangeCheck();
                    strength = GUILayout.HorizontalSlider(strength, 0, 1);
                    if (EditorGUI.EndChangeCheck()) preview.Pose(setup, expression, strength);
                    if (GUILayout.Button("Reset view", EditorStyles.miniButton, GUILayout.Width(74))) preview.Reset();
                }
                GUILayout.Space(6);
                if (compact)
                {
                    int next = EditorGUILayout.Popup((int)expression, labels);
                    if (next != (int)expression) Select((MEModel.Expression)next);
                }
                else
                {
                    DrawExpressionList(left);
                }
            }
            GUILayout.Space(compact ? 4 : 10);
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(labels[(int)expression], EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(counts[(int)expression] == 0))
                        if (GUILayout.Button("Clear expression", EditorStyles.miniButton))
                        {
                            setup.bindings.RemoveAll(b => b.expression == expression);
                            Rebuild();
                        }
                }
                EditorGUI.BeginChangeCheck();
                mesh = EditorGUILayout.Popup(mesh, meshNames);
                using (new EditorGUILayout.HorizontalScope())
                {
                    query = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
                    assignedOnly = GUILayout.Toggle(assignedOnly, "Assigned", EditorStyles.miniButton, GUILayout.Width(68));
                }
                if (EditorGUI.EndChangeCheck()) shapeScroll = Vector2.zero;
                GUILayout.Space(5);
                if (setup.bindings.Any(b => !setup.ValidBinding(b)))
                {
                    if (GUILayout.Button("Remove missing assignments"))
                    {
                        setup.bindings.RemoveAll(b => !setup.ValidBinding(b));
                        Rebuild();
                    }
                }
                if (meshes.Length == 0)
                    EditorGUILayout.HelpBox("No mesh has blendshapes. Check Import BlendShapes in the Model tab.", MessageType.Info);
                shapeScroll = EditorGUILayout.BeginScrollView(shapeScroll, GUILayout.ExpandHeight(true));
                int last = -1;
                foreach (var item in shapes)
                {
                    if (mesh != 0 && mesh != item.mesh) continue;
                    if (query.Length > 0 && item.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    bool assigned = active.TryGetValue((item.renderer, item.name), out var b);
                    if (assignedOnly && !assigned) continue;
                    if (last != item.mesh)
                    {
                        GUILayout.Space(4);
                        GUILayout.Label(meshNames[item.mesh], EditorStyles.wordWrappedMiniLabel);
                        last = item.mesh;
                    }
                    var line = EditorGUILayout.GetControlRect(false, 41);
                    if (assigned) EditorGUI.DrawRect(line, MESDK.Tint);
                    GUI.Label(new Rect(line.x + 4, line.y, line.width - 8, 19), new GUIContent(item.name, item.name));
                    EditorGUI.BeginChangeCheck();
                    float next = EditorGUI.Slider(new Rect(line.x + 4, line.y + 19, line.width - 8, 18), assigned ? b.weight : 0, 0, 100);
                    if (EditorGUI.EndChangeCheck()) Assign(item.renderer, item.name, next);
                }
                if (last == -1 && meshes.Length != 0)
                    EditorGUILayout.HelpBox(assignedOnly ? "No assignments match. Switch off Assigned to show all shapes." : "No matching shapes.", MessageType.None);
                EditorGUILayout.EndScrollView();
            }
        }
    }

    void DrawExpressionList(float left)
    {
        expressionScroll = EditorGUILayout.BeginScrollView(expressionScroll, GUILayout.Width(left), GUILayout.ExpandHeight(true));
        for (int i = 0; i < labels.Length; i++)
        {
            var r = EditorGUILayout.GetControlRect(false, 23);
            bool chosen = (int)expression == i;
            if (chosen) EditorGUI.DrawRect(r, MESDK.Highlight);
            var name = new Rect(r.x + 8, r.y + 2, r.width - 44, 19);
            GUI.Label(name, labels[i], chosen ? EditorStyles.boldLabel : EditorStyles.label);
            if (counts[i] > 0) GUI.Label(new Rect(r.xMax - 30, r.y + 2, 24, 19), counts[i].ToString(), EditorStyles.centeredGreyMiniLabel);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Select((MEModel.Expression)i);
        }
        EditorGUILayout.EndScrollView();
    }

    public void Dispose() => preview.Dispose();
}
