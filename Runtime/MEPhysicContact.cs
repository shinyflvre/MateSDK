using UnityEngine;

internal sealed class MEPhysicContact
{
    internal MEPhysicCollider source;
    internal bool active;
    internal bool simulated;
    internal Vector3 point;
    internal float size;
    Vector3 a, b, lastA, lastB;
    float radius;
    bool plane, inside, spherical, valid;

    internal void Sample(bool reset)
    {
        bool wasValid = valid;
        lastA = a;
        lastB = b;
        if (source)
        {
            valid = source.isActiveAndEnabled;
            if (!valid) return;
            source.Geometry(out var center, out var axis, out radius, out var half);
            plane = source.shapeType == MEPhysicCollider.Shape.Plane;
            inside = source.insideBounds;
            spherical = source.bonesAsSpheres;
            a = center - axis * half;
            b = plane ? (inside ? -axis : axis) : center + axis * half;
        }
        else if (simulated)
        {
            valid = active;
            a = b = point;
            radius = size;
        }
        else
        {
            valid = false;
            return;
        }
        if (!wasValid || reset)
        {
            lastA = a;
            lastB = b;
        }
    }

    static float Project(Vector3 u, Vector3 v, Vector3 offset)
    {
        float uu = u.sqrMagnitude, vv = v.sqrMagnitude;
        if (uu < 1e-12f) return 1f;
        float du = Vector3.Dot(u, offset);
        if (vv < 1e-12f) return Mathf.Clamp01(-du / uu);
        float uv = Vector3.Dot(u, v), dv = Vector3.Dot(v, offset);
        float determinant = uu * vv - uv * uv;
        float along = determinant > 1e-10f * uu * vv ? Mathf.Clamp01((uv * dv - vv * du) / determinant) : 1f;
        float h = (uv * along + dv) / vv;
        if (h < 0f) return Mathf.Clamp01(-du / uu);
        if (h > 1f) return Mathf.Clamp01((uv - du) / uu);
        return along;
    }

    internal bool Push(Vector3 origin, ref Vector3 end, float thickness, float alpha, Vector3 fallback)
    {
        if (!valid) return false;
        Vector3 u = Vector3.LerpUnclamped(lastA, a, alpha);
        Vector3 v = Vector3.LerpUnclamped(lastB, b, alpha);
        if (plane)
        {
            Vector3 normal = v.normalized;
            float depth = thickness - Vector3.Dot(end - u, normal);
            if (depth <= 0f) return false;
            end += normal * depth;
            return true;
        }

        var limb = v - u;
        var rod = end - origin;
        float extent = inside ? Mathf.Max(0, radius - thickness) : radius + thickness;
        float sq = limb.sqrMagnitude;
        float t = 1f;
        if (!spherical && !inside)
        {
            var root = origin - u;
            if (sq > 1e-12f) root -= limb * Mathf.Clamp01(Vector3.Dot(root, limb) / sq);
            float clearance = root.sqrMagnitude - extent * extent;
            if (clearance > 0)
            {
                float span = Mathf.Max(1e-12f, Mathf.Min(rod.sqrMagnitude, extent * extent));
                float closest = Project(rod, limb, origin - u);
                t = Mathf.Lerp(1f, closest, clearance / (.25f * span));
            }
        }
        var delta = origin + rod * t - u;
        if (sq > 1e-12f) delta -= limb * Mathf.Clamp01(Vector3.Dot(delta, limb) / sq);
        float distance2 = delta.sqrMagnitude;
        if (inside ? distance2 <= extent * extent : distance2 >= extent * extent) return false;

        float distance = Mathf.Sqrt(distance2);
        var direction = distance > .000001f ? delta / distance : Vector3.ProjectOnPlane(fallback, limb).normalized;
        if (direction.sqrMagnitude < .01f)
            direction = Vector3.Cross(rod, Mathf.Abs(rod.x) > Mathf.Abs(rod.y) ? Vector3.up : Vector3.right).normalized;
        float correction = (extent - distance) * t / (t * t + .025f);
        end += direction * correction;
        return true;
    }
}
