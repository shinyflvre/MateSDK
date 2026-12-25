using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class MEPhysicConversion
{
    internal enum Choice { Ask, Convert, Skip }
    const string BoneType = "VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone";
    const string ColliderType = "VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider";
    readonly List<MEPhysicYaml> files = new();
    internal int bones, colliders, recovered, missing, native;
    internal bool Detected => bones + colliders > 0;
    internal string Issue(Choice choice) => Detected && choice == Choice.Ask
        ? "Choose whether to convert VRChat PhysBones before exporting." : null;

    static bool Is(MonoBehaviour component, string fullName) => component && component.GetType().FullName == fullName;

    internal static MEPhysicConversion Scan(GameObject model)
    {
        var scan = new MEPhysicConversion();
        if (!model) return scan;
        foreach (var m in model.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!m) scan.missing++;
            else if (m is MEPhysicBone) scan.native++;
            else if (Is(m, BoneType)) scan.bones++;
            else if (Is(m, ColliderType)) scan.colliders++;
        }
        if (scan.missing == 0) return scan;
        var scopes = new Dictionary<(string, GameObject), MEPhysicYaml>();
        MEPhysicYaml Scope(string path, GameObject root)
        {
            if (!scopes.TryGetValue((path, root), out var result))
                scopes[(path, root)] = result = new MEPhysicYaml();
            return result;
        }

        bool saved = !EditorUtility.IsPersistent(model) && !string.IsNullOrEmpty(model.scene.path);
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            var host = t.gameObject;
            var instance = PrefabUtility.GetNearestPrefabInstanceRoot(host);
            var original = EditorUtility.IsPersistent(host) ? host : PrefabUtility.GetCorrespondingObjectFromSource(host);
            if (saved && !original)
            {
                var scene = Scope(model.scene.path, model);
                scene.hosts[(long)GlobalObjectId.GetGlobalObjectIdSlow(host).targetObjectId] = t;
                scene.transforms[(long)GlobalObjectId.GetGlobalObjectIdSlow(t).targetObjectId] = t;
            }
            while (original)
            {
                string path = AssetDatabase.GetAssetPath(original);
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(original, out _, out long id) &&
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(original.transform, out _, out long transformID))
                {
                    var scope = Scope(path, instance ? instance : model);
                    scope.hosts[id] = t;
                    scope.transforms[transformID] = t;
                }
                var next = PrefabUtility.GetCorrespondingObjectFromSource(original);
                if (next == original) break;
                original = next;
            }
        }

        var cache = new Dictionary<string, List<MEPhysicYaml.Record>>();
        foreach (var entry in scopes)
        {
            var path = entry.Key.Item1;
            var scope = entry.Value;
            if (!cache.TryGetValue(path, out var blocks)) cache[path] = blocks = MEPhysicYaml.Read(path);
            foreach (var block in blocks)
            {
                if (!scope.hosts.TryGetValue(block.owner, out var host) || !host) continue;
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(host.gameObject) == 0) continue;
                if (host.GetComponents<MonoBehaviour>().Any(m => Is(m, block.collider ? ColliderType : BoneType))) continue;
                scope.selected.Add(block);
                if (block.collider) scan.colliders++;
                else scan.bones++;
                scan.recovered++;
            }
            if (scope.selected.Count > 0) scan.files.Add(scope);
        }
        return scan;
    }

    static void Match(Transform from, Transform to, Dictionary<Transform, Transform> map)
    {
        if (from.childCount != to.childCount) throw new InvalidDataException("Avatar hierarchy changed during conversion. Bake the avatar first.");
        map.Add(from, to);
        for (int i = 0; i < from.childCount; i++) Match(from.GetChild(i), to.GetChild(i), map);
    }

    static void Transfer(MonoBehaviour original, MonoBehaviour target)
    {
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original), target);
        target.enabled = original.enabled;
        using var source = new SerializedObject(original);
        using var destination = new SerializedObject(target);
        var p = source.GetIterator();
        while (p.Next(true))
        {
            if (p.propertyType != SerializedPropertyType.AnimationCurve) continue;
            var copy = destination.FindProperty(p.propertyPath);
            if (copy != null) copy.animationCurveValue = p.animationCurveValue;
        }
        destination.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ConvertLive(GameObject clone, bool convert)
    {
        var input = clone.GetComponentsInChildren<MonoBehaviour>(true);
        var links = new Dictionary<Object, MEPhysicCollider>();
        if (convert)
        {
            foreach (var source in input)
            {
                if (!Is(source, ColliderType)) continue;
                var collider = source.gameObject.AddComponent<MEPhysicCollider>();
                Transfer(source, collider);
                CheckRoot(collider.Root, clone);
                links[source] = collider;
            }
            foreach (var source in input)
            {
                if (!Is(source, BoneType)) continue;
                var chain = source.gameObject.AddComponent<MEPhysicBone>();
                Transfer(source, chain);
                using var props = new SerializedObject(source);
                chain.rootTransform = props.FindProperty("rootTransform").objectReferenceValue as Transform;
                CheckRoot(chain.Root, clone);
                var ignored = props.FindProperty("ignoreTransforms");
                chain.ignoreTransforms = new List<Transform>();
                for (int j = 0; j < ignored.arraySize; j++)
                {
                    var item = ignored.GetArrayElementAtIndex(j).objectReferenceValue as Transform;
                    if (item) CheckRoot(item, clone);
                    chain.ignoreTransforms.Add(item);
                }
                var list = props.FindProperty("colliders");
                chain.colliders = new List<MEPhysicCollider>();
                for (int j = 0; j < list.arraySize; j++)
                {
                    var c = list.GetArrayElementAtIndex(j).objectReferenceValue;
                    if (!c) chain.colliders.Add(null);
                    else if (links.TryGetValue(c, out var replacement)) chain.colliders.Add(replacement);
                    else throw new InvalidDataException("The collider on " + source.name + " is outside the export root.");
                }
            }
        }
        foreach (var source in input)
            if (Is(source, BoneType) || Is(source, ColliderType)) Object.DestroyImmediate(source);
    }

    static void CheckRoot(Transform t, GameObject clone)
    {
        if (!t.IsChildOf(clone.transform))
            throw new InvalidDataException("Physics transform " + t.name + " is outside the export root. Bake the full avatar first.");
    }

    internal void Apply(GameObject model, GameObject clone, Choice choice)
    {
        if (clone == model || EditorUtility.IsPersistent(clone)) throw new InvalidOperationException("Conversion requires a temporary model copy.");
        var error = Issue(choice);
        if (error != null) throw new InvalidOperationException(error);
        bool convert = choice == Choice.Convert;
        if (Detected) ConvertLive(clone, convert);
        if (convert && files.Count != 0)
        {
            var copies = new Dictionary<Transform, Transform>();
            Match(model.transform, clone.transform, copies);
            foreach (var file in files)
            {
                file.colliders.Clear();
                foreach (var r in file.selected)
                {
                    if (!r.collider) continue;
                    var c = copies[file.hosts[r.owner]].gameObject.AddComponent<MEPhysicCollider>();
                    file.colliders[r.id] = c;
                    file.Apply(r, c, copies);
                }
                foreach (var r in file.selected)
                    if (!r.collider) file.Apply(r, copies[file.hosts[r.owner]].gameObject.AddComponent<MEPhysicBone>(), copies);
            }
        }
        if (clone.GetComponentInChildren<MEPhysicBone>(true) && !clone.GetComponent<MEPhysicRig>())
            clone.AddComponent<MEPhysicRig>();
    }
}
