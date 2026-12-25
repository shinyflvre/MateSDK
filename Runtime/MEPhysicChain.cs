using System.Collections.Generic;
using UnityEngine;

internal sealed class MEPhysicChain
{
    internal const int SimulationRate = 120;
    internal readonly MEPhysicBone bone;
    internal readonly List<Joint> joints = new();
    internal readonly List<MEPhysicContact> contacts = new();
    internal bool suspended;
    internal bool acceptsPointer;
    internal float angle, stretch, squish;
    internal bool grabbed, posed;
    int grabHash, poseHash, angleHash, stretchHash, squishHash;
    readonly Animator animator;
    readonly RuntimeAnimatorController controller;

    internal MEPhysicChain(MEPhysicBone source, Animator owner, HashSet<Transform> roots, HashSet<Transform> claimed)
    {
        bone = source;
        animator = owner;
        controller = owner ? owner.runtimeAnimatorController : null;
        if (controller && !string.IsNullOrEmpty(source.parameter))
        {
            foreach (var p in owner.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Bool)
                {
                    if (p.name == source.parameter + "_IsGrabbed") grabHash = p.nameHash;
                    if (p.name == source.parameter + "_IsPosed") poseHash = p.nameHash;
                }
                if (p.type == AnimatorControllerParameterType.Float)
                {
                    if (p.name == source.parameter + "_Angle") angleHash = p.nameHash;
                    if (p.name == source.parameter + "_Stretch") stretchHash = p.nameHash;
                    if (p.name == source.parameter + "_Squish") squishHash = p.nameHash;
                }
            }
        }
        int depth = Visit(source.Root, 0, roots, claimed);
        foreach (var j in joints) j.Configure(bone, j.level / (float)Mathf.Max(1, depth - 1));
    }

    int Visit(Transform node, int depth, HashSet<Transform> roots, HashSet<Transform> claimed)
    {
        var children = new List<Transform>();
        for (int i = 0; i < node.childCount; i++)
        {
            var c = node.GetChild(i);
            if (bone.ignoreTransforms != null && bone.ignoreTransforms.Contains(c)) continue;
            if (bone.ignoreOtherPhysBones && roots.Contains(c)) continue;
            children.Add(c);
        }
        bool branch = children.Count > 1;
        var axis = children.Count == 0 ? bone.endpointPosition : children[0].localPosition;
        if (branch && bone.multiChildType == MEPhysicBone.Branch.Average)
        {
            axis = Vector3.zero;
            foreach (var c in children) axis += c.localPosition / children.Count;
        }
        if (branch && bone.multiChildType == MEPhysicBone.Branch.Ignore) axis = Vector3.zero;
        if (axis.sqrMagnitude > 1e-12f && claimed.Add(node))
        {
            joints.Add(new Joint(node, !branch && children.Count == 1 ? children[0] : null, axis, depth));
            depth++;
        }
        int longest = depth;
        foreach (var c in children) longest = Mathf.Max(longest, Visit(c, depth, roots, claimed));
        return longest;
    }

    internal void WriteParameters()
    {
        if ((grabHash | poseHash | angleHash | stretchHash | squishHash) == 0 || !controller ||
            !animator || !animator.isActiveAndEnabled || animator.runtimeAnimatorController != controller) return;
        if (grabHash != 0) animator.SetBool(grabHash, grabbed);
        if (poseHash != 0) animator.SetBool(poseHash, posed);
        if (angleHash != 0) animator.SetFloat(angleHash, angle);
        if (stretchHash != 0) animator.SetFloat(stretchHash, stretch);
        if (squishHash != 0) animator.SetFloat(squishHash, squish);
    }

    internal void Reset()
    {
        angle = stretch = squish = 0;
        grabbed = posed = false;
        foreach (var joint in joints) joint.Restore(true);
        WriteParameters();
    }

    internal sealed class Joint
    {
        internal readonly Transform node;
        internal readonly int level;
        internal Vector3 end;
        internal float collisionRadius;
        internal bool ready;
        readonly Transform child;
        readonly Vector3 axis;
        readonly Vector3 initialDown;
        Vector3 velocity, lastPivot, restChild, lastChild, restScale, lastScale;
        Quaternion rest, lastApplied, lastBasis;
        float lastLength;
        float frequency, drag, retention, weight, gravity, falloff, inertia, radius;
        float xLimit, zLimit, min, max, lengthMotion;
        Quaternion tilt;
        bool written, displaced, scaledTip;

        internal Joint(Transform pivot, Transform next, Vector3 local, int depth)
        {
            node = pivot;
            level = depth;
            child = next;
            axis = local;
            rest = node.localRotation;
            restScale = node.localScale;
            restChild = local;
            initialDown = Quaternion.Inverse(node.rotation) * Vector3.down;
        }

        internal void Configure(MEPhysicBone b, float t)
        {
            float Read(float v, AnimationCurve curve) => v * (curve != null && curve.length > 0 ? curve.Evaluate(t) : 1f);
            float pull = Mathf.Clamp01(Read(b.pull, b.pullCurve));
            float spring = Mathf.Clamp01(Read(b.spring, b.springCurve));
            bool advanced = b.integrationType == MEPhysicBone.Integration.Advanced;
            float stiffness = advanced ? Mathf.Clamp01(Read(b.stiffness, b.stiffnessCurve)) : 0;
            frequency = Mathf.Sqrt(pull) * (advanced ? 31f : 28f);
            drag = Mathf.Lerp(Mathf.Max(10f, 2.2f * frequency), advanced ? 2.2f : 4.2f, spring);
            retention = b.version == MEPhysicBone.Version.Version_1_1 ? stiffness : 0;
            if (b.version == MEPhysicBone.Version.Version_1_0) frequency += stiffness * 12f;
            weight = advanced ? .98f : .8f;
            gravity = Mathf.Clamp(Read(b.gravity, b.gravityCurve), -1f, 1f);
            falloff = Mathf.Clamp01(Read(b.gravityFalloff, b.gravityFalloffCurve));
            inertia = Mathf.Clamp01(Read(b.immobile, b.immobileCurve));
            radius = Mathf.Max(0, Read(b.radius, b.radiusCurve));
            xLimit = Mathf.Clamp(Read(b.maxAngleX, b.maxAngleXCurve), 0, 180) * Mathf.Deg2Rad;
            zLimit = Mathf.Clamp(Read(b.maxAngleZ, b.maxAngleZCurve), 0, 180) * Mathf.Deg2Rad;
            tilt = Quaternion.Euler(Read(b.limitRotation.x, b.limitRotationXCurve),
                Read(b.limitRotation.y, b.limitRotationYCurve), Read(b.limitRotation.z, b.limitRotationZCurve));
            max = 1 + Mathf.Max(0, Read(b.maxStretch, b.maxStretchCurve));
            min = b.version == MEPhysicBone.Version.Version_1_1 ? 1 - Mathf.Clamp01(Read(b.maxSquish, b.maxSquishCurve)) : 1;
            lengthMotion = b.version == MEPhysicBone.Version.Version_1_1 ? Mathf.Clamp01(Read(b.stretchMotion, b.stretchMotionCurve)) : 0;
        }

        internal void Restore(bool reset)
        {
            if (node && written && Mathf.Abs(Quaternion.Dot(node.localRotation, lastApplied)) > .999999f) node.localRotation = rest;
            if (child && displaced && (child.localPosition - lastChild).sqrMagnitude < 1e-12f) child.localPosition = restChild;
            if (node && scaledTip && (node.localScale - lastScale).sqrMagnitude < 1e-12f) node.localScale = restScale;
            written = displaced = scaledTip = false;
            if (reset) ready = false;
        }

        Vector3 Limit(Vector3 dir, Quaternion frame, MEPhysicBone.Limit limit)
        {
            if (limit == MEPhysicBone.Limit.None) return dir;
            if (limit == MEPhysicBone.Limit.Angle) return Vector3.RotateTowards(frame * Vector3.up, dir, xLimit, 0);
            var local = Quaternion.Inverse(frame) * dir;
            float pitch = Mathf.Clamp(Mathf.Atan2(local.z, local.y), -xLimit, xLimit);
            float side = limit == MEPhysicBone.Limit.Hinge ? 0f :
                Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-local.x, -1, 1)), -zLimit, zLimit);
            float c = Mathf.Cos(side);
            return frame * new Vector3(-Mathf.Sin(side), c * Mathf.Cos(pitch), c * Mathf.Sin(pitch));
        }

        internal void Step(MEPhysicChain chain, MEPhysicRig rig, Vector3 worldDelta, float dt, int steps, bool reset)
        {
            if (!node || !node.gameObject.activeInHierarchy) { ready = false; return; }
            var b = chain.bone;
            if (scaledTip)
            {
                if ((node.localScale - lastScale).sqrMagnitude < 1e-12f) node.localScale = restScale;
                scaledTip = false;
            }
            if (b.isAnimated)
            {
                rest = node.localRotation;
                if (child) restChild = child.localPosition;
            }
            Vector3 pivot = node.position;
            Quaternion basis = node.parent ? node.parent.rotation * rest : rest;
            Vector3 local = child ? restChild : axis;
            var scale = node.lossyScale;
            Vector3 scaled = Vector3.Scale(local, scale);
            float length = scaled.magnitude;
            if (length < .000001f) { ready = false; return; }
            var unit = scaled / length;
            var limitLocal = b.limitType == MEPhysicBone.Limit.None ? Quaternion.identity :
                Quaternion.FromToRotation(Vector3.up, unit) * tilt;
            Vector3 home = basis * unit;
            collisionRadius = radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            if (!ready || reset || length > lastLength * 1.25f || length < lastLength * .8f ||
                (pivot - lastPivot).sqrMagnitude > Mathf.Max(.000001f, 64f * length * length) ||
                Mathf.Abs(Quaternion.Dot(lastBasis, basis)) < .60f)
            {
                lastBasis = basis;
                lastPivot = pivot;
                lastLength = length;
                end = pivot + home * length;
                velocity = Vector3.zero;
                ready = true;
            }

            var baseDirection = home;
            bool modern = b.version == MEPhysicBone.Version.Version_1_1;
            var down = Vector3.down - (basis * initialDown) * falloff;
            if (modern && gravity != 0f)
            {
                float strength = Mathf.Clamp01(down.magnitude * Mathf.Abs(gravity));
                if (strength > 0) baseDirection = Vector3.Slerp(home, down.normalized * Mathf.Sign(gravity), strength).normalized;
            }
            float step = dt > 0 ? 1f / SimulationRate : 0f;
            float fraction = dt > 0 ? Mathf.Min(1, dt * SimulationRate / steps) : 1f;
            var equilibriumLocal = Quaternion.Inverse(basis) * baseDirection * length;
            float decay = Mathf.Exp(-drag * step);
            var prior = lastPivot;
            var priorFrame = lastBasis;
            float response = b.immobileType == MEPhysicBone.Immobility.AllMotion ? inertia : 0;
            var pointer = chain.acceptsPointer ? rig.Pointer : null;
            bool held = rig.Target(this, out var target);
            Vector3 offset = end - lastPivot;
            float ratio = min == max ? 1f : Mathf.Clamp(offset.magnitude / length, min, max);
            for (int i = 1; i <= steps; i++)
            {
                float f = i / (float)steps;
                var origin = Vector3.LerpUnclamped(lastPivot, pivot, f);
                var frame = Quaternion.SlerpUnclamped(lastBasis, basis, f);
                var direction = frame * unit;
                var relative = frame * Quaternion.Inverse(priorFrame);
                var inherited = Vector3.LerpUnclamped(offset, relative * offset, response + (1f - response) * retention);
                var travel = origin - prior;
                if (b.immobileType == MEPhysicBone.Immobility.World) travel -= worldDelta * (inertia / steps);
                var start = inherited - travel * ((1f - response) * weight);
                var equilibrium = frame * equilibriumLocal;
                velocity = Vector3.LerpUnclamped(velocity, relative * velocity, response);
                var previousVelocity = velocity;
                var acceleration = (equilibrium - start) * (frequency * frequency);
                if (!modern) acceleration += down * (gravity * length * 90f);
                acceleration += rig.ExternalForce * (length * 95f * (1f - response));
                velocity = Vector3.ClampMagnitude((velocity + acceleration * step) * decay, length * 20f);
                var free = start + velocity * step;
                if (held) free = Vector3.Lerp(free, target - origin, 1f - Mathf.Pow(1f - Mathf.Lerp(.06f, 1f, b.grabMovement), step * 60));
                float previousRatio = ratio;
                ratio = Mathf.Clamp(Mathf.Lerp(1, free.magnitude / length, held ? 1 : lengthMotion), min, max);
                Vector3 dir = free.sqrMagnitude > 1e-14f ? free.normalized : direction;
                var limitFrame = frame * limitLocal;
                dir = Limit(dir, limitFrame, b.limitType);
                var predicted = origin + dir * (length * ratio);
                for (int pass = 0; pass < 3; pass++)
                {
                    bool hit = false;
                    foreach (var contact in chain.contacts)
                        hit |= contact.Push(origin, ref predicted, collisionRadius, f, direction);
                    if (pointer != null) hit |= pointer.Push(origin, ref predicted, collisionRadius, f, direction);
                    if (!hit) break;
                    var reach = predicted - origin;
                    if (reach.sqrMagnitude < 1e-14f) { predicted = origin + dir * length * ratio; break; }
                    ratio = Mathf.Clamp(reach.magnitude / length, min, max);
                    dir = Limit(reach.normalized, limitFrame, b.limitType);
                    predicted = origin + dir * (length * ratio);
                }
                offset = predicted - origin;
                velocity = Vector3.ProjectOnPlane(velocity, dir);
                float into = Vector3.Dot(velocity, offset - free);
                if (into < 0 && !held) velocity -= (offset - free) * (into / Mathf.Max(1e-12f, (offset - free).sqrMagnitude));
                if (fraction < .99999f)
                {
                    velocity = Vector3.LerpUnclamped(previousVelocity, velocity, fraction);
                    var partial = Vector3.LerpUnclamped(start, offset, fraction);
                    if (partial.sqrMagnitude > 1e-14f)
                    {
                        ratio = Mathf.LerpUnclamped(previousRatio, ratio, fraction);
                        offset = Limit(partial.normalized, limitFrame, b.limitType) * (length * ratio);
                    }
                }
                prior = origin;
                priorFrame = frame;
            }
            var solved = offset.sqrMagnitude > 1e-14f ? offset.normalized : home;
            if (!Finite(solved) || !Finite(velocity) || !Finite(offset))
            {
                ready = false;
                Restore(true);
                return;
            }
            node.rotation = Quaternion.FromToRotation(home, solved) * basis;
            lastApplied = node.localRotation;
            written = true;
            if (child && (max > 1f || min < 1f))
            {
                child.localPosition = lastChild = restChild * ratio;
                displaced = true;
            }
            else if (!child && node.childCount == 0 && Mathf.Abs(ratio - 1f) > .00001f)
            {
                restScale = node.localScale;
                int component = Mathf.Abs(unit.x) > Mathf.Abs(unit.y) ? 0 : 1;
                if (Mathf.Abs(unit.z) > Mathf.Abs(unit[component])) component = 2;
                lastScale = restScale;
                lastScale[component] *= Mathf.Max(.001f, ratio);
                node.localScale = lastScale;
                scaledTip = true;
            }
            end = pivot + offset;
            lastPivot = pivot;
            lastBasis = basis;
            lastLength = length;
            if (!string.IsNullOrEmpty(b.parameter))
            {
                chain.angle = Mathf.Max(chain.angle, Vector3.Angle(home, solved) / 180f);
                if (max > 1) chain.stretch = Mathf.Max(chain.stretch, (ratio - 1) / (max - 1));
                if (min < 1) chain.squish = Mathf.Max(chain.squish, (1 - ratio) / (1 - min));
            }
        }

        static bool Finite(Vector3 v) => v.sqrMagnitude < float.PositiveInfinity;
    }
}
