using UnityEngine;

[AddComponentMenu("MateEngine/ME Physic Colliders")]
public sealed class MEPhysicCollider : MonoBehaviour
{
    public enum Shape { Sphere, Capsule, Plane }
    public Transform rootTransform;
    public Shape shapeType;
    public bool insideBounds;
    [Min(0)] public float radius = .05f;
    [Min(0)] public float height = .2f;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;
    public bool bonesAsSpheres;
    public MEPhysicAccess globalCollision;
    public bool globalCollisionAllowSelf = true;
    public bool globalCollisionAllowOthers = true;
    public MEPhysicContent globalCollisionFlags;
    public Transform Root => rootTransform ? rootTransform : transform;

    internal bool Global => shapeType != Shape.Plane &&
        (globalCollision == MEPhysicAccess.True || globalCollision == MEPhysicAccess.Other && globalCollisionAllowSelf);

    internal static float Scale(Transform root)
    {
        var s = root.lossyScale;
        return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
    }

    public void Geometry(out Vector3 center, out Vector3 axis, out float size, out float half)
    {
        var root = Root;
        var scale = Scale(root);
        center = root.TransformPoint(position);
        axis = (root.rotation * rotation.normalized) * Vector3.up;
        size = Mathf.Max(0, radius) * scale;
        half = shapeType == Shape.Capsule ? Mathf.Max(0, height * .5f - radius) * scale : 0;
    }

    MEPhysicRig rig;
    void OnEnable() => Notify();
    void OnDisable() => Notify();
    void OnValidate()
    {
        if (rig) rig.Refresh();
    }
    void Notify()
    {
        if (!Application.isPlaying) return;
        rig = GetComponentInParent<MEPhysicRig>(true);
        if (rig) rig.Refresh();
    }
}
