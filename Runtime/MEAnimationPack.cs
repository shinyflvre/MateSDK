using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed partial class MEAnimationPack : MonoBehaviour
{
    [Serializable]
    public sealed class Replacement
    {
        public string slot;
        public AnimationClip clip;
    }

    public Replacement[] replacements = Array.Empty<Replacement>();
}
