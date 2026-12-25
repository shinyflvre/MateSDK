using System;
using System.Collections.Generic;
using UnityEngine;

public enum MEPhysicAccess { False, True, Other }
[Flags] public enum MEPhysicContent { Nothing = 0, Avatar = 1, World = 2, Everything = -1 }

[Serializable]
public class MEPhysicFilter
{
    public bool allowSelf = true;
    public bool allowOthers = true;
    public MEPhysicContent contentTypes = MEPhysicContent.Everything;
}

[AddComponentMenu("MateEngine/ME Physic Bones")]
public sealed class MEPhysicBone : MonoBehaviour
{
    public enum Version { Version_1_0, Version_1_1 }
    public enum Integration { Simplified, Advanced }
    public enum Branch { Ignore, First, Average }
    public enum Immobility { AllMotion, World }
    public enum Limit { None, Angle, Hinge, Polar }

    public Version version = Version.Version_1_1;
    public Transform rootTransform;
    public List<Transform> ignoreTransforms = new();
    public bool ignoreOtherPhysBones = true;
    public Vector3 endpointPosition;
    public Branch multiChildType;
    public Integration integrationType;
    [Range(0, 1)] public float pull = .2f;
    public AnimationCurve pullCurve;
    [Range(0, 1)] public float spring = .2f;
    public AnimationCurve springCurve;
    [Range(0, 1)] public float stiffness = .2f;
    public AnimationCurve stiffnessCurve;
    [Range(-1, 1)] public float gravity;
    public AnimationCurve gravityCurve;
    [Range(0, 1)] public float gravityFalloff;
    public AnimationCurve gravityFalloffCurve;
    public Immobility immobileType;
    [Range(0, 1)] public float immobile;
    public AnimationCurve immobileCurve;
    public Limit limitType;
    [Range(0, 180)] public float maxAngleX = 45;
    public AnimationCurve maxAngleXCurve;
    [Range(0, 180)] public float maxAngleZ = 45;
    public AnimationCurve maxAngleZCurve;
    public Vector3 limitRotation;
    public AnimationCurve limitRotationXCurve, limitRotationYCurve, limitRotationZCurve;
    [Min(0)] public float radius;
    public AnimationCurve radiusCurve;
    public MEPhysicAccess allowCollision = MEPhysicAccess.True;
    public MEPhysicFilter collisionFilter = new();
    public List<MEPhysicCollider> colliders = new();
    [Range(0, 1)] public float stretchMotion;
    public AnimationCurve stretchMotionCurve;
    [Range(0, 5)] public float maxStretch;
    public AnimationCurve maxStretchCurve;
    [Range(0, 1)] public float maxSquish;
    public AnimationCurve maxSquishCurve;
    public MEPhysicAccess allowGrabbing = MEPhysicAccess.True;
    public MEPhysicFilter grabFilter = new();
    public MEPhysicAccess allowPosing = MEPhysicAccess.True;
    public MEPhysicFilter poseFilter = new();
    public bool snapToHand;
    [Range(0, 1)] public float grabMovement = .5f;
    public bool isAnimated, resetWhenDisabled;
    public string parameter;
    public bool showGizmos = true;
    [Range(0, 1)] public float boneOpacity = .5f, limitOpacity = .5f;

    public Transform Root => rootTransform ? rootTransform : transform;
    internal MEPhysicRig rig;

    internal static bool Allowed(MEPhysicAccess rule, MEPhysicFilter filter) =>
        rule == MEPhysicAccess.True || rule == MEPhysicAccess.Other && (filter == null || filter.allowSelf);

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        rig = GetComponentInParent<MEPhysicRig>();
        if (!rig)
        {
            var animator = GetComponentInParent<Animator>();
            var host = animator ? animator.gameObject : transform.root.gameObject;
            rig = host.AddComponent<MEPhysicRig>();
        }
        rig.Refresh();
    }

    void OnDisable()
    {
        if (rig) rig.Suspend(this);
    }

    void OnValidate()
    {
        if (rig) rig.Refresh();
    }

    public void ResetPose()
    {
        if (rig) rig.ResetPose();
    }
}
