using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[Serializable]
internal sealed class MEStageExporter
{
    const int CoverWidth = 416, CoverHeight = 192;
    public Transform spawn;
    public string title;
    public string author;
    public Texture2D cover;
    [NonSerialized] int sceneHandle;
    [NonSerialized] int markers;

    static bool Excluded(Transform t) => t.CompareTag("EditorOnly") || (t.gameObject.hideFlags & HideFlags.DontSaveInBuild) != 0;

    static Transform FindSpawn(Scene scene, out int count)
    {
        Transform found = null;
        count = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var point in root.GetComponentsInChildren<MEStageLife>(true))
            {
                if (Excluded(point.transform)) continue;
                found = point.transform;
                count++;
            }
        return count == 1 ? found : null;
    }

    internal void Refresh()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (sceneHandle != scene.handle)
        {
            if (sceneHandle != 0)
            {
                spawn = null;
                title = null;
                cover = null;
            }
            sceneHandle = scene.handle;
            if (string.IsNullOrEmpty(title)) title = scene.name;
        }
        var marker = FindSpawn(scene, out markers);
        if (!spawn || spawn.gameObject.scene != scene) spawn = marker;
    }

    internal string Issue()
    {
        if (PrefabStageUtility.GetCurrentPrefabStage() != null) return "Open a Unity scene to export a stage.";
        if (!spawn) return markers > 1 ? "Select one of the spawn points in your scene." : "Choose a spawn point on the stage floor.";
        if (spawn.gameObject.scene != SceneManager.GetActiveScene()) return "The spawn must belong to the active scene.";
        for (var t = spawn; t; t = t.parent)
            if (Excluded(t)) return "The spawn is inside an editor-only object.";
        if (Vector3.ProjectOnPlane(spawn.forward, Vector3.up).sqrMagnitude < .0001f) return "Point the blue arrow toward the audience.";
        if (string.IsNullOrWhiteSpace(title)) return "Enter a stage name.";
        if (cover && (cover.width < CoverWidth || cover.height < CoverHeight || cover.width * CoverHeight != cover.height * CoverWidth))
            return $"Choose a {CoverWidth} × {CoverHeight} px stage cover or a larger 13:6 image. Set Non Power of 2 to None in its import settings.";
        return null;
    }

    internal void Draw(MESDK owner)
    {
        var scene = SceneManager.GetActiveScene();
        if (sceneHandle != scene.handle) Refresh();
        using (new EditorGUILayout.VerticalScope(MESDK.Panel))
        {
            using (owner.DetailsPanel())
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    MESDK.Heading("ME Stage Life");
                    EditorGUILayout.LabelField("Active Scene", scene.name, EditorStyles.boldLabel);
                    title = EditorGUILayout.TextField("Stage Name", title, GUILayout.Height(22));
                    GUILayout.Space(5);
                    author = EditorGUILayout.TextField("Stage Author", author, GUILayout.Height(22));
                }
                cover = owner.ImageField("Stage Cover", cover);
            }
            GUILayout.Label($"Optional cover   ·   {CoverWidth} × {CoverHeight} px PNG   ·   Larger 13:6 images are scaled down.", EditorStyles.wordWrappedMiniLabel);
        }
        GUILayout.Space(9);
        using (new EditorGUILayout.VerticalScope(MESDK.Panel))
        {
            MESDK.Heading("Avatar spawn");
            GUILayout.Label("Place the spawn where the avatar's feet should touch the floor. Aim the blue Z arrow toward the audience.", EditorStyles.wordWrappedLabel);
            GUILayout.Space(6);
            spawn = (Transform)EditorGUILayout.ObjectField("Spawn", spawn, typeof(Transform), true, GUILayout.Height(22));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Create Spawn", GUILayout.Height(26)))
                {
                    var point = new GameObject("Stage Spawn");
                    Undo.RegisterCreatedObjectUndo(point, "Create stage spawn");
                    Undo.AddComponent<MEStageLife>(point);
                    spawn = point.transform;
                    Selection.activeGameObject = point;
                    Tools.current = Tool.Move;
                }
                if (GUILayout.Button("Find Spawn", GUILayout.Height(26))) spawn = FindSpawn(scene, out markers);
                using (new EditorGUI.DisabledScope(!spawn))
                    if (GUILayout.Button("Select", GUILayout.Height(26))) Selection.activeTransform = spawn;
            }
        }
        EditorGUILayout.HelpBox("The active scene is copied for export. Cameras, audio listeners and EditorOnly objects are excluded. Use Unity's Built-in Render Pipeline and remove custom scripts.", MessageType.Info);
        GUILayout.Label("Workshop   ·   " + MEStageLife.WorkshopTag, EditorStyles.boldLabel);
        owner.ExportButton(Issue(), "Export .ME Stage", title, Export);
    }

    static void Check(Transform t)
    {
        if (Excluded(t)) return;
        foreach (var script in t.GetComponents<MonoBehaviour>())
            if (!MEStageLife.Supports(script))
                throw new InvalidOperationException("Remove " + (script ? script.GetType().Name : "the missing script") + " from " + t.name + " or mark the object EditorOnly.");
        if (t.TryGetComponent<Canvas>(out var canvas) && canvas.renderMode != RenderMode.WorldSpace)
            throw new InvalidOperationException("Use a World Space canvas for " + t.name + " or mark it EditorOnly.");
        foreach (Transform child in t) Check(child);
    }

    static void Map(Transform source, Transform copy, Dictionary<Object, Object> objects)
    {
        objects[source.gameObject] = copy.gameObject;
        var origin = source.GetComponents<Component>();
        var clone = copy.GetComponents<Component>();
        if (origin.Length != clone.Length || source.childCount != copy.childCount)
            throw new InvalidOperationException("The hierarchy changed while copying " + source.name);
        for (int i = 0; i < origin.Length; i++)
            if (origin[i] && clone[i]) objects[origin[i]] = clone[i];
        for (int i = source.childCount - 1; i >= 0; i--)
        {
            if (Excluded(source.GetChild(i))) Object.DestroyImmediate(copy.GetChild(i).gameObject);
            else Map(source.GetChild(i), copy.GetChild(i), objects);
        }
    }

    static void Reconnect(Component component, Dictionary<Object, Object> objects)
    {
        if (component is Transform) return;
        using var data = new SerializedObject(component);
        var p = data.GetIterator();
        while (p.Next(true))
        {
            if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
            var target = p.objectReferenceValue;
            if (!target || EditorUtility.IsPersistent(target)) continue;
            if (objects.TryGetValue(target, out var clone)) p.objectReferenceValue = clone;
            else if ((target is Component c && c.gameObject.scene != component.gameObject.scene) ||
                     (target is GameObject go && go.scene != component.gameObject.scene))
                p.objectReferenceValue = null;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void CaptureLighting(MEStageLife marker, Dictionary<Object, Object> objects)
    {
        marker.skybox = RenderSettings.skybox;
        var source = LightmapSettings.lightmaps;
        var indices = new Dictionary<int, int>();
        var maps = new List<MEStageLife.BakedMap>();
        var surfaces = new List<MEStageLife.BakedSurface>();
        foreach (var pair in objects)
        {
            if (!(pair.Key is Renderer renderer) || !(pair.Value is Renderer copy) || !copy) continue;
            int id = renderer.lightmapIndex;
            if (id < 0 || id >= source.Length || !source[id].lightmapColor) continue;
            if (!indices.TryGetValue(id, out int index))
            {
                var baked = source[id];
                indices[id] = index = maps.Count;
                maps.Add(new MEStageLife.BakedMap { color = baked.lightmapColor, direction = baked.lightmapDir, mask = baked.shadowMask });
            }
            surfaces.Add(new MEStageLife.BakedSurface { renderer = copy, index = index, scaleOffset = renderer.lightmapScaleOffset });
        }
        marker.maps = maps.ToArray();
        marker.surfaces = surfaces.ToArray();
        marker.lightmapsMode = LightmapSettings.lightmapsMode;
    }

    internal void Export(string path)
    {
        string issue = Issue();
        if (issue != null) throw new InvalidOperationException(issue);
        var source = spawn.gameObject.scene;
        var roots = source.GetRootGameObjects().Where(root => !Excluded(root.transform)).ToArray();
        foreach (var root in roots) Check(root.transform);
        using var build = new MEPackageBuild(path);
        string prefab;
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var container = new GameObject(MEStageLife.PrefabName);
            SceneManager.MoveGameObjectToScene(container, preview);
            container.SetActive(false);
            var objects = new Dictionary<Object, Object>();
            foreach (var root in roots)
            {
                var clone = Object.Instantiate(root, container.transform, false);
                clone.name = root.name;
                Map(root.transform, clone.transform, objects);
            }
            foreach (var camera in container.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(camera);
            foreach (var listener in container.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(listener);
            foreach (var marker in container.GetComponentsInChildren<MEStageLife>(true)) Object.DestroyImmediate(marker);
            foreach (var component in container.GetComponentsInChildren<Component>(true))
                if (component) Reconnect(component, objects);
            var origin = (Transform)objects[spawn];
            var point = origin.gameObject.AddComponent<MEStageLife>();
            CaptureLighting(point, objects);
            if (!container.GetComponentInChildren<Renderer>(true) && !container.GetComponentInChildren<Terrain>(true))
                throw new InvalidOperationException("Add visible scenery before exporting the stage.");
            prefab = build.SavePrefab(container, MEStageLife.PrefabName);
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }

        if (cover)
        {
            var thumb = MEModelExporter.Thumbnail(cover, CoverWidth, CoverHeight);
            try { build.Cover("thumb.png", thumb.EncodeToPNG()); }
            finally { Object.DestroyImmediate(thumb); }
        }
        build.Mod(prefab, title.Trim(), string.IsNullOrWhiteSpace(author) ? "Unknown" : author.Trim(), MEStageLife.WorkshopTag,
            bundleName: MEStageLife.BundleName);
    }

    [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
    static void DrawSpawn(MEStageLife marker, GizmoType type)
    {
        var t = marker.transform;
        var dir = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
        using (new Handles.DrawingScope(new Color(1f, .29f, .59f)))
        {
            Handles.DrawWireDisc(t.position, Vector3.up, .32f);
            if (dir.sqrMagnitude > .01f)
                Handles.ArrowHandleCap(0, t.position, Quaternion.LookRotation(dir), .68f, EventType.Repaint);
            Handles.Label(t.position + Vector3.up * .12f, "Stage spawn");
        }
    }
}
