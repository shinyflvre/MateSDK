using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Serializable]
internal sealed class MEModelSetup
{
    public GameObject source;
    public string title;
    public string author;
    public Texture2D image;
    public List<MEModel.Binding> bindings = new();
    public bool skipExpressions;
    public bool hasVrm;
    public bool usesPlatformTools;
    public MEPhysicConversion.Choice physicsChoice;
    [NonSerialized] MEPhysicConversion physics;
    internal MEPhysicConversion Physics => physics ??= MEPhysicConversion.Scan(source);
    internal void ScanPhysics() => physics = MEPhysicConversion.Scan(source);

    internal void Select(GameObject model)
    {
        source = model;
        physics = null;
        physicsChoice = MEPhysicConversion.Choice.Ask;
        var info = source ? source.GetComponent<MEModel>() : null;
        title = info ? info.modelName : source ? source.name : "";
        author = info ? info.author : "";
        image = info ? info.thumbnail : null;
        bindings.Clear();
        if (info && info.bindings != null)
            foreach (var binding in info.bindings)
                if (binding != null) bindings.Add(Copy(binding, binding.renderer));
        skipExpressions = false;
        LoadRecipe();
        RefreshVrm();
    }

    static object Read(object obj, string name)
    {
        if (obj == null || obj is Object unityObject && !unityObject) return null;
        var type = obj.GetType();
        return type.GetField(name)?.GetValue(obj) ?? type.GetProperty(name)?.GetValue(obj);
    }

    internal void RefreshVrm()
    {
        hasVrm = false;
        usesPlatformTools = false;
        if (!source) return;
        var components = source.GetComponentsInChildren<MonoBehaviour>(true);
        foreach (var component in components)
        {
            if (!component) continue;
            var ns = component.GetType().Namespace ?? "";
            if (ns.StartsWith("VRC.", StringComparison.Ordinal) || ns.IndexOf("vrcfury", StringComparison.OrdinalIgnoreCase) >= 0 ||
                ns.IndexOf("modular_avatar", StringComparison.OrdinalIgnoreCase) >= 0) usesPlatformTools = true;
        }
        foreach (var component in components)
        {
            if (!component) continue;
            var type = component.GetType().FullName;
            bool legacy = type == "VRM.VRMBlendShapeProxy" && component.gameObject == source;
            if (!legacy && type != "UniVRM10.Vrm10Instance") continue;
            var avatar = legacy ? Read(component, "BlendShapeAvatar") : Read(Read(component, "Vrm"), "Expression");
            if (!(Read(avatar, "Clips") is IEnumerable clips)) continue;
            foreach (var entry in clips)
            {
                var clip = legacy ? entry : Read(entry, "Item2");
                if (!(Read(clip, legacy ? "Values" : "MorphTargetBindings") is Array values) || values.Length == 0) continue;
                hasVrm = true;
                return;
            }
        }
    }

    internal bool ValidBinding(MEModel.Binding b)
    {
        return b != null && b.renderer && b.renderer.transform.IsChildOf(source.transform) &&
               b.renderer.sharedMesh && !string.IsNullOrEmpty(b.shape) &&
               b.renderer.sharedMesh.GetBlendShapeIndex(b.shape) >= 0 &&
               b.weight > 0 && b.weight <= 100 && Enum.IsDefined(typeof(MEModel.Expression), b.expression);
    }

    internal string RigIssue()
    {
        if (!source) return "Choose a Humanoid prefab or a scene object.";
        if (!source.TryGetComponent<Animator>(out var animator) || !animator.avatar ||
            !animator.avatar.isValid || !animator.avatar.isHuman)
            return "Select the root with a valid Humanoid Animator. Check the Rig tab of the model import settings.";
        return null;
    }

    internal string Issue()
    {
        var rig = RigIssue();
        if (rig != null) return rig;
        var physicsIssue = Physics.Issue(physicsChoice);
        if (physicsIssue != null) return physicsIssue;
        if (bindings.Any(b => !ValidBinding(b))) return "A mapped mesh or shape changed. Review the missing assignments.";
        if (bindings.Count == 0 && !hasVrm && !skipExpressions)
            return "You are missing assigned Blendshapes for MateEngine Facial Expressions. Please add the blendshapes using our editor";
        if (string.IsNullOrWhiteSpace(title)) return "Enter the model name.";
        if (string.IsNullOrWhiteSpace(author)) return "Enter the creator's name.";
        return null;
    }

    internal static SkinnedMeshRenderer Resolve(GameObject from, GameObject to, SkinnedMeshRenderer original)
    {
        if (from == to) return original;
        var path = new Stack<int>();
        var node = original.transform;
        while (node != from.transform)
        {
            if (!node) throw new InvalidOperationException("The selected mesh is outside the model.");
            path.Push(node.GetSiblingIndex());
            node = node.parent;
        }
        var copy = to.transform;
        while (path.Count > 0) copy = copy.GetChild(path.Pop());
        var index = Array.IndexOf(original.GetComponents<SkinnedMeshRenderer>(), original);
        var resolved = copy.GetComponents<SkinnedMeshRenderer>()[index];
        if (resolved.sharedMesh != original.sharedMesh)
            throw new InvalidOperationException("The mesh changed. Select the model again.");
        return resolved;
    }

    static MEModel.Binding Copy(MEModel.Binding b, SkinnedMeshRenderer renderer)
    {
        return new MEModel.Binding { expression = b.expression, renderer = renderer, shape = b.shape, weight = b.weight };
    }

    internal void Write(GameObject destination, Texture2D thumbnail)
    {
        var mapped = bindings.Select(b => Copy(b, Resolve(source, destination, b.renderer))).ToArray();
        var model = destination.GetComponent<MEModel>();
        if (!model) model = destination.AddComponent<MEModel>();
        model.formatVersion = 2;
        model.modelName = title?.Trim();
        model.author = author?.Trim();
        model.thumbnail = thumbnail;
        model.bindings = mapped;
    }

    [Serializable]
    sealed class Recipe
    {
        public string title, author, thumbnail;
        public MEPhysicConversion.Choice physicsChoice;
        public bool skipExpressions;
        public List<Assignment> assignments = new();
    }

    [Serializable]
    sealed class Assignment
    {
        public MEModel.Expression expression;
        public string renderer;
        public string shape;
        public float weight;
    }

    static string Id(Object obj) => obj ? GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString() : "";

    static T Find<T>(string id) where T : Object
    {
        if (string.IsNullOrEmpty(id) || !GlobalObjectId.TryParse(id, out var guid)) return null;
        return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(guid) as T;
    }

    string RecipePath()
    {
        if (!source || (!EditorUtility.IsPersistent(source) && string.IsNullOrEmpty(source.scene.path))) return null;
        return System.IO.Path.Combine("UserSettings", "MateSDK", Id(source) + ".json");
    }

    internal void Save()
    {
        if (!source || bindings.Any(b => !ValidBinding(b))) throw new InvalidOperationException("Review the selected model and assignments.");
        var path = RecipePath();
        if (path == null) throw new InvalidOperationException("Save your scene first so Unity can remember references. You can also export directly.");
        var recipe = new Recipe { title = title, author = author, thumbnail = Id(image), skipExpressions = skipExpressions, physicsChoice = physicsChoice };
        foreach (var b in bindings)
            recipe.assignments.Add(new Assignment { expression = b.expression, renderer = Id(b.renderer), shape = b.shape, weight = b.weight });
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        System.IO.File.WriteAllText(path, JsonUtility.ToJson(recipe, true));
    }

    void LoadRecipe()
    {
        var path = RecipePath();
        if (path == null || !System.IO.File.Exists(path)) return;
        try
        {
            var recipe = JsonUtility.FromJson<Recipe>(System.IO.File.ReadAllText(path));
            if (recipe?.assignments == null) return;
            title = recipe.title;
            author = recipe.author;
            image = Find<Texture2D>(recipe.thumbnail);
            skipExpressions = recipe.skipExpressions;
            physicsChoice = recipe.physicsChoice;
            bindings = recipe.assignments.Select(a => new MEModel.Binding
            {
                expression = a.expression, renderer = Find<SkinnedMeshRenderer>(a.renderer), shape = a.shape, weight = a.weight
            }).ToList();
        }
        catch (Exception ex) { Debug.LogWarning("Cannot read MateSDK setup. " + ex.Message); }
    }
}
