using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(18000)]
[DisallowMultipleComponent]
[AddComponentMenu("MateEngine/ME Physic Rig")]
public sealed class MEPhysicRig : MonoBehaviour
{
    public Vector3 ExternalForce { get; set; }
    public int JointCount { get; private set; }
    public bool IsHolding => selected != null && !posed;
    public bool IsPosed => selected != null && posed;
    readonly List<MEPhysicChain> chains = new();
    readonly List<MEPhysicContact> shapes = new();
    readonly MEPhysicContact pointer = new() { simulated = true };
    MEPhysicChain.Joint selected;
    MEPhysicChain held;
    Animator animator;
    RuntimeAnimatorController controller;
    Vector3 grabOffset, grabPosition, lastPosition;
    Quaternion lastRotation;
    float lastScale;
    bool posed;
    bool dirty = true, reset = true;

    void OnEnable() => Refresh();
    void OnValidate() => Refresh();

    void OnDisable()
    {
        foreach (var chain in chains) chain.Reset();
        pointer.active = false;
        Release(false);
        chains.Clear();
        shapes.Clear();
        JointCount = 0;
    }

    public void Refresh() => dirty = true;
    public void ResetPose() => reset = true;

    internal void Suspend(MEPhysicBone bone)
    {
        foreach (var chain in chains)
        {
            if (chain.bone != bone) continue;
            if (chain == held) Release(false);
            if (bone.resetWhenDisabled) chain.Reset();
            chain.suspended = true;
        }
    }

    public void SetPointer(Vector3 position, float radius)
    {
        pointer.active = radius > 0;
        pointer.size = radius;
        pointer.point = position;
    }

    public void ClearPointer() => pointer.active = false;
    internal MEPhysicContact Pointer => pointer.active ? pointer : null;

    public bool TryGrab(Vector3 point, float reach)
    {
        Release(false);
        float nearest = float.PositiveInfinity;
        foreach (var chain in chains)
        {
            var b = chain.bone;
            if (chain.suspended || !b || !MEPhysicBone.Allowed(b.allowGrabbing, b.grabFilter)) continue;
            foreach (var j in chain.joints)
            {
                if (!j.ready) continue;
                float distance = (j.end - point).magnitude;
                if (distance > j.collisionRadius + reach || distance >= nearest) continue;
                nearest = distance;
                held = chain;
                selected = j;
            }
        }
        if (selected == null) return false;
        grabOffset = held.bone.snapToHand ? Vector3.zero : selected.end - point;
        MoveGrab(point);
        return true;
    }

    public void MoveGrab(Vector3 point)
    {
        if (IsHolding) grabPosition = point + grabOffset;
    }

    public void Release(bool pose)
    {
        if (pose && selected != null && held.bone && MEPhysicBone.Allowed(held.bone.allowPosing, held.bone.poseFilter))
        {
            grabPosition = transform.InverseTransformPoint(selected.end);
            posed = true;
            return;
        }
        selected = null;
        held = null;
        posed = false;
    }

    internal bool Target(MEPhysicChain.Joint joint, out Vector3 target)
    {
        target = posed ? transform.TransformPoint(grabPosition) : grabPosition;
        return joint == selected;
    }

    static int Depth(Transform t)
    {
        int n = 0;
        while (t) { n++; t = t.parent; }
        return n;
    }

    void Rebuild()
    {
        foreach (var c in chains) c.Reset();
        Release(false);
        shapes.Clear();
        chains.Clear();
        JointCount = 0;
        animator = GetComponent<Animator>();
        controller = animator ? animator.runtimeAnimatorController : null;
        var roots = new HashSet<Transform>();
        var claimed = new HashSet<Transform>();
        var bones = GetComponentsInChildren<MEPhysicBone>(true);
        var colliders = GetComponentsInChildren<MEPhysicCollider>(true);
        var lookup = new Dictionary<MEPhysicCollider, MEPhysicContact>();

        MEPhysicContact Contact(MEPhysicCollider c)
        {
            if (lookup.TryGetValue(c, out var item)) return item;
            item = new MEPhysicContact { source = c };
            lookup[c] = item;
            shapes.Add(item);
            return item;
        }

        foreach (var b in bones)
            if (b && b.isActiveAndEnabled && b.rig == this) roots.Add(b.Root);
        System.Array.Sort(bones, (x, y) => Depth(x.Root).CompareTo(Depth(y.Root)));
        foreach (var b in bones)
        {
            if (!b || !b.isActiveAndEnabled || b.rig != this || !b.Root.IsChildOf(transform)) continue;
            var chain = new MEPhysicChain(b, animator, roots, claimed);
            if (chain.joints.Count == 0) continue;
            JointCount += chain.joints.Count;
            chains.Add(chain);
            if (b.colliders != null)
                foreach (var c in b.colliders)
                    if (c && !chain.contacts.Contains(Contact(c))) chain.contacts.Add(Contact(c));
            if (!MEPhysicBone.Allowed(b.allowCollision, b.collisionFilter)) continue;
            foreach (var c in colliders)
                if (c && c.Global && !chain.contacts.Contains(Contact(c))) chain.contacts.Add(Contact(c));
            chain.acceptsPointer = true;
        }
        dirty = false;
        reset = true;
    }

    void Update()
    {
        foreach (var chain in chains)
        {
            if (!chain.bone || chain.suspended) continue;
            if (chain.bone.isAnimated)
                foreach (var joint in chain.joints) joint.Restore(false);
        }
    }

    internal bool deferSimulation;

    void LateUpdate()
    {
        if (!deferSimulation) Simulate(Time.deltaTime);
    }

    internal void Simulate(float dt)
    {
        if (dirty || (animator && controller != animator.runtimeAnimatorController)) Rebuild();
        if (chains.Count == 0) return;
        float scale = MEPhysicCollider.Scale(transform);
        Vector3 delta = transform.position - lastPosition;
        if (dt > .125f || dt < 0 || lastScale <= 0 || Mathf.Abs(scale / lastScale - 1f) > .08f ||
            delta.sqrMagnitude > .35f * scale * scale || Mathf.Abs(Quaternion.Dot(lastRotation, transform.rotation)) < .70f)
            reset = true;
        if (reset) { delta = Vector3.zero; Release(false); }
        lastPosition = transform.position;
        lastRotation = transform.rotation;
        lastScale = scale;
        dt = Mathf.Clamp(dt, 0, 1f / 10f);
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * MEPhysicChain.SimulationRate), 1, 12);
        foreach (var contact in shapes) contact.Sample(reset);
        pointer.Sample(reset);
        foreach (var chain in chains)
        {
            if (chain.suspended || !chain.bone) continue;
            chain.angle = chain.squish = chain.stretch = 0;
            chain.grabbed = held == chain && !posed;
            chain.posed = held == chain && posed;
            foreach (var joint in chain.joints) joint.Step(chain, this, delta, dt, steps, reset);
            chain.WriteParameters();
        }
        reset = false;
    }
}
