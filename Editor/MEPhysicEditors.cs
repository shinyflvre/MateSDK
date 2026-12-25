using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MEPhysicBone)), CanEditMultipleObjects]
internal sealed class MEPhysicBoneEditor : Editor
{
    bool rig = true, forces = true, limits, collision = true, stretch, interaction, options, display;
    SerializedProperty Prop(string key) => serializedObject.FindProperty(key);
    void Field(string key) => EditorGUILayout.PropertyField(Prop(key), true);
    void Scalar(string key, string title = null)
    {
        var prop = Prop(key);
        var curve = Prop(key + "Curve");
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PropertyField(prop, new GUIContent(title ?? prop.displayName));
            EditorGUILayout.PropertyField(curve, GUIContent.none, GUILayout.Width(55));
        }
    }

    void Filter(string key, string filter)
    {
        Field(key);
        if (Prop(key).intValue == (int)MEPhysicAccess.Other) Field(filter);
    }

    bool Section(ref bool open, string label)
    {
        GUILayout.Space(4);
        return open = EditorGUILayout.Foldout(open, label, true, EditorStyles.foldoutHeader);
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        Field("version");
        if (Section(ref rig, "Transforms"))
        {
            Field("rootTransform");
            Field("ignoreTransforms");
            Field("ignoreOtherPhysBones");
            Field("endpointPosition");
            Field("multiChildType");
        }
        bool modern = Prop("version").intValue != 0;
        if (Section(ref forces, "Forces"))
        {
            Field("integrationType");
            bool advanced = Prop("integrationType").intValue == 1;
            Scalar("pull");
            Scalar("spring", advanced ? "Momentum" : "Spring");
            if (advanced) Scalar("stiffness");
            Scalar("gravity");
            Scalar("gravityFalloff");
            Field("immobileType");
            Scalar("immobile");
            GUILayout.Label("Curves multiply each value from root to tip.", EditorStyles.wordWrappedMiniLabel);
        }
        if (Section(ref limits, "Limits"))
        {
            Field("limitType");
            int mode = Prop("limitType").intValue;
            if (mode != 0)
            {
                Scalar("maxAngleX");
                if (mode == 3) Scalar("maxAngleZ");
                Field("limitRotation");
                Field("limitRotationXCurve");
                Field("limitRotationYCurve");
                Field("limitRotationZCurve");
            }
        }
        if (Section(ref collision, "Collision"))
        {
            Scalar("radius");
            Filter("allowCollision", "collisionFilter");
            Field("colliders");
        }
        if (Section(ref stretch, "Stretch and squish"))
        {
            if (modern) Scalar("stretchMotion");
            Scalar("maxStretch");
            if (modern) Scalar("maxSquish");
        }
        if (Section(ref interaction, "Interaction"))
        {
            Filter("allowGrabbing", "grabFilter");
            Filter("allowPosing", "poseFilter");
            Field("snapToHand");
            Field("grabMovement");
            GUILayout.Label("MateEngine uses local interaction permissions. Remote permissions are stored only.", EditorStyles.wordWrappedMiniLabel);
        }
        if (Section(ref options, "Animation"))
        {
            Field("isAnimated");
            Field("resetWhenDisabled");
            Field("parameter");
        }
        if (Section(ref display, "Scene view"))
        {
            Field("showGizmos");
            Field("boneOpacity");
            Field("limitOpacity");
        }
        serializedObject.ApplyModifiedProperties();
    }

    void OnSceneGUI()
    {
        var b = (MEPhysicBone)target;
        if (!b.showGizmos) return;
        var roots = new System.Collections.Generic.HashSet<Transform>();
        if (b.ignoreOtherPhysBones)
            foreach (var other in b.Root.GetComponentsInChildren<MEPhysicBone>(true)) roots.Add(other.Root);
        Draw(b, b.Root, roots, 0);
    }

    static void Draw(MEPhysicBone b, Transform t, System.Collections.Generic.HashSet<Transform> roots, int level)
    {
        if (level > 256) return;
        int n = 0;
        for (int i = 0; i < t.childCount; i++)
        {
            var c = t.GetChild(i);
            if (roots.Contains(c) || b.ignoreTransforms.Contains(c)) continue;
            n++;
            Segment(t.position, c.position, b, t, level);
            Draw(b, c, roots, level + 1);
        }
        if (n == 0 && b.endpointPosition.sqrMagnitude > 0) Segment(t.position, t.TransformPoint(b.endpointPosition), b, t, level);
    }

    static void Segment(Vector3 start, Vector3 end, MEPhysicBone b, Transform t, int level)
    {
        var line = end - start;
        if (line.sqrMagnitude < 1e-12f) return;
        using (new Handles.DrawingScope(new Color(1f, .32f, .66f, b.boneOpacity)))
        {
            Handles.DrawAAPolyLine(3f, start, end);
            float radius = b.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y), Mathf.Abs(t.lossyScale.z));
            if (radius > 0) MEPhysicColliderEditor.Ring(end, radius);
        }
        if (b.limitType == MEPhysicBone.Limit.None || level != 0) return;
        var frame = t.rotation * Quaternion.FromToRotation(Vector3.up, Quaternion.Inverse(t.rotation) * line.normalized) * Quaternion.Euler(b.limitRotation);
        using (new Handles.DrawingScope(new Color(.35f, .85f, 1, b.limitOpacity)))
        {
            Handles.DrawWireArc(start, frame * Vector3.right, frame * Quaternion.Euler(-b.maxAngleX, 0, 0) * Vector3.up, 2 * b.maxAngleX, line.magnitude);
            if (b.limitType == MEPhysicBone.Limit.Hinge) return;
            float angle = b.limitType == MEPhysicBone.Limit.Angle ? b.maxAngleX : b.maxAngleZ;
            Handles.DrawWireArc(start, frame * Vector3.forward, frame * Quaternion.Euler(0, 0, -angle) * Vector3.up, 2 * angle, line.magnitude);
        }
    }
}

[CustomEditor(typeof(MEPhysicCollider)), CanEditMultipleObjects]
internal sealed class MEPhysicColliderEditor : Editor
{
    void Field(string key) => EditorGUILayout.PropertyField(serializedObject.FindProperty(key), true);

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        Field("rootTransform");
        Field("shapeType");
        var type = (MEPhysicCollider.Shape)serializedObject.FindProperty("shapeType").intValue;
        Field("insideBounds");
        if (type != MEPhysicCollider.Shape.Plane) Field("radius");
        if (type == MEPhysicCollider.Shape.Capsule) Field("height");
        Field("position");
        var rot = serializedObject.FindProperty("rotation");
        EditorGUI.BeginChangeCheck();
        var euler = EditorGUILayout.Vector3Field("Rotation", rot.quaternionValue.eulerAngles);
        if (EditorGUI.EndChangeCheck()) rot.quaternionValue = Quaternion.Euler(euler);
        if (type != MEPhysicCollider.Shape.Plane)
        {
            Field("bonesAsSpheres");
            Field("globalCollision");
            if (serializedObject.FindProperty("globalCollision").intValue == 2)
            {
                Field("globalCollisionAllowSelf");
                Field("globalCollisionAllowOthers");
                Field("globalCollisionFlags");
            }
        }
        serializedObject.ApplyModifiedProperties();
    }

    internal static void Ring(Vector3 center, float radius)
    {
        Handles.DrawWireDisc(center, Vector3.up, radius);
        Handles.DrawWireDisc(center, Vector3.right, radius);
        Handles.DrawWireDisc(center, Vector3.forward, radius);
    }

    void OnSceneGUI()
    {
        var c = (MEPhysicCollider)target;
        c.Geometry(out var center, out var axis, out float radius, out float half);
        var q = c.Root.rotation * c.rotation;
        using (new Handles.DrawingScope(new Color(.35f, 1f, .77f, .85f)))
        {
            if (c.shapeType == MEPhysicCollider.Shape.Plane)
            {
                float extent = HandleUtility.GetHandleSize(center);
                Handles.DrawWireDisc(center, axis, extent);
                Handles.DrawLine(center, center + axis * (c.insideBounds ? -extent : extent));
            }
            else
            {
                Ring(center + axis * half, radius);
                if (half > 0)
                {
                    Ring(center - axis * half, radius);
                    for (int i = 0; i < 4; i++)
                    {
                        var p = center + q * Quaternion.Euler(0, i * 90, 0) * Vector3.forward * radius;
                        Handles.DrawLine(p + axis * half, p - axis * half);
                    }
                }
            }
        }
        EditorGUI.BeginChangeCheck();
        bool rotate = Tools.current == Tool.Rotate;
        if (rotate) q = Handles.RotationHandle(q, center);
        else if (Tools.current == Tool.Move) center = Handles.PositionHandle(center, q);
        if (!EditorGUI.EndChangeCheck()) return;
        Undo.RecordObject(c, "Edit ME Physic Collider");
        if (rotate) c.rotation = Quaternion.Inverse(c.Root.rotation) * q;
        else c.position = c.Root.InverseTransformPoint(center);
        PrefabUtility.RecordPrefabInstancePropertyModifications(c);
    }
}
