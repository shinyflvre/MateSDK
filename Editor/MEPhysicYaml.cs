using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

internal sealed class MEPhysicYaml
{
    const string Library = "2a2c05204084d904aa4945ccff20d8e5";
    const string BoneID = "1661641543";
    const string ColliderID = "-1631200402";
    static readonly Regex Reference = new(@"fileID:\s*(-?\d+)");
    static readonly Regex Row = new(@"^  ([a-zA-Z_]\w*): *(.*)$");
    static readonly Regex Entry = new(@"^ +(?:- )?([a-zA-Z_]\w*): *(.*)$");
    static readonly Regex Numbers = new(@"[xyzw]:\s*([-+eE\d.]+)");
    internal sealed class Record
    {
        internal long id;
        internal long owner;
        internal bool collider;
        internal string[] lines;
    }

    internal static List<Record> Read(string path)
    {
        var result = new List<Record>();
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return result;
        using var reader = File.OpenText(path);
        if (!(reader.ReadLine()?.StartsWith("%YAML") ?? false)) return result;
        long id = 0, owner = 0;
        var block = new List<string>();
        bool match = false, collider = false;
        while (true)
        {
            var line = reader.ReadLine();
            if (line == null || line.StartsWith("--- !u!", StringComparison.Ordinal))
            {
                if (match) result.Add(new Record { id = id, owner = owner, collider = collider, lines = block.ToArray() });
                if (line == null) break;
                block.Clear();
                match = false;
                owner = id = 0;
                if (line.StartsWith("--- !u!114 &", StringComparison.Ordinal))
                    long.TryParse(line.Substring(12), out id);
                continue;
            }
            if (id == 0) continue;
            if (line.StartsWith("  m_GameObject:", StringComparison.Ordinal)) owner = Ref(line);
            if (line.StartsWith("  m_Script:", StringComparison.Ordinal))
            {
                if (!line.Contains(Library)) { id = 0; continue; }
                string script = Reference.Match(line).Groups[1].Value;
                collider = script == ColliderID;
                match = collider || script == BoneID;
                if (!match) { id = 0; continue; }
            }
            block.Add(line);
        }
        return result;
    }

    internal readonly Dictionary<long, Transform> hosts = new();
    internal readonly Dictionary<long, Transform> transforms = new();
    internal readonly Dictionary<long, MEPhysicCollider> colliders = new();
    internal readonly List<Record> selected = new();

    static long Ref(string line)
    {
        var m = Reference.Match(line);
        return m.Success ? long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
    }

    static float Number(string text)
    {
        if (text == "Infinity" || text == ".inf") return float.PositiveInfinity;
        if (text == "-Infinity" || text == "-.inf") return float.NegativeInfinity;
        return float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    static WrapMode Wrap(string value) => value == "2" ? WrapMode.ClampForever : value == "4" ? WrapMode.PingPong : WrapMode.Loop;

    static void Curve(SerializedProperty property, string[] lines, int start, int end)
    {
        var keys = new List<Keyframe>();
        var modes = new List<int>();
        var key = new Keyframe();
        bool found = false;
        var curve = new AnimationCurve();
        for (int i = start; i < end; i++)
        {
            var item = Entry.Match(lines[i]);
            if (!item.Success) continue;
            string value = item.Groups[2].Value;
            switch (item.Groups[1].Value)
            {
                case "time":
                    if (found) keys.Add(key);
                    key = new Keyframe { time = Number(value) };
                    found = true;
                    break;
                case "value": key.value = Number(value); break;
                case "inSlope": key.inTangent = Number(value); break;
                case "outSlope": key.outTangent = Number(value); break;
                case "inWeight": key.inWeight = Number(value); break;
                case "outWeight": key.outWeight = Number(value); break;
                case "weightedMode": key.weightedMode = (WeightedMode)int.Parse(value); break;
                case "tangentMode": modes.Add(int.Parse(value, CultureInfo.InvariantCulture)); break;
                case "m_PreInfinity": curve.preWrapMode = Wrap(value); break;
                case "m_PostInfinity": curve.postWrapMode = Wrap(value); break;
            }
        }
        if (found) keys.Add(key);
        curve.keys = keys.ToArray();
        property.animationCurveValue = curve;
        if (modes.Count == 0) return;
        var stored = property.FindPropertyRelative("m_Curve");
        if (stored == null || modes.Count != stored.arraySize) return;
        for (int i = 0; i < modes.Count; i++)
        {
            var mode = stored.GetArrayElementAtIndex(i).FindPropertyRelative("tangentMode");
            if (mode != null) mode.intValue = modes[i];
        }
    }

    static void Scalar(SerializedProperty p, string value)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Float: p.floatValue = Number(value); break;
            case SerializedPropertyType.Boolean: p.boolValue = value == "1" || value == "true"; break;
            case SerializedPropertyType.Integer:
            case SerializedPropertyType.Enum: p.intValue = int.Parse(value, CultureInfo.InvariantCulture); break;
            case SerializedPropertyType.String:
                if (value.Length > 1 && value[0] == '"') value = Regex.Unescape(value.Substring(1, value.Length - 2));
                else if (value.Length > 1 && value[0] == '\'') value = value.Substring(1, value.Length - 2).Replace("''", "'");
                p.stringValue = value;
                break;
            case SerializedPropertyType.Vector3:
            case SerializedPropertyType.Quaternion:
                var v = Numbers.Matches(value).Cast<Match>().Select(m => Number(m.Groups[1].Value)).ToArray();
                if (p.propertyType == SerializedPropertyType.Vector3) p.vector3Value = new Vector3(v[0], v[1], v[2]);
                else p.quaternionValue = new Quaternion(v[0], v[1], v[2], v[3]);
                break;
        }
    }

    internal void Apply(Record record, MonoBehaviour target, Dictionary<Transform, Transform> copies)
    {
        Transform Resolve(long id)
        {
            if (id == 0) return null;
            if (transforms.TryGetValue(id, out var t) && copies.TryGetValue(t, out var result)) return result;
            throw new InvalidDataException("A PhysBone on " + target.name + " points outside this prefab. Bake the avatar with its dependencies first.");
        }
        if (target is MEPhysicBone bone) bone.ignoreOtherPhysBones = false;
        using var data = new SerializedObject(target);
        var lines = record.lines;
        for (int i = 0; i < lines.Length; i++)
        {
            var m = Row.Match(lines[i]);
            if (!m.Success) continue;
            string name = m.Groups[1].Value;
            string value = m.Groups[2].Value;
            if (name.StartsWith("m_", StringComparison.Ordinal) && name != "m_Enabled") continue;
            var p = data.FindProperty(name);
            if (p == null) continue;
            int end = i + 1;
            while (end < lines.Length && !Row.IsMatch(lines[end])) end++;
            if (name == "rootTransform") p.objectReferenceValue = Resolve(Ref(value));
            else if (name == "ignoreTransforms" || name == "colliders")
            {
                p.arraySize = 0;
                for (int k = i + 1; k < end; k++)
                {
                    if (!lines[k].StartsWith("  - ", StringComparison.Ordinal)) continue;
                    long id = Ref(lines[k]);
                    var item = p.GetArrayElementAtIndex(p.arraySize++);
                    if (name == "ignoreTransforms") item.objectReferenceValue = Resolve(id);
                    else if (id == 0) item.objectReferenceValue = null;
                    else if (colliders.TryGetValue(id, out var c)) item.objectReferenceValue = c;
                    else throw new InvalidDataException("Missing collider reference on " + target.name + ". Bake the full prefab first.");
                }
            }
            else if (p.propertyType == SerializedPropertyType.AnimationCurve)
                Curve(p, lines, i + 1, end);
            else if (p.propertyType == SerializedPropertyType.Generic)
            {
                for (int k = i + 1; k < end; k++)
                {
                    var item = Entry.Match(lines[k]);
                    if (!item.Success) continue;
                    var field = p.FindPropertyRelative(item.Groups[1].Value);
                    if (field != null) Scalar(field, item.Groups[2].Value);
                }
            }
            else Scalar(p, value);
            i = end - 1;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
