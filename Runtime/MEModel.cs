using System;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("")]
public sealed class MEModel : MonoBehaviour
{
    public enum Expression
    {
        Blink, Blink_L, Blink_R, LookUp, LookDown, LookLeft, LookRight,
        Neutral, A, I, U, E, O, Joy, Angry, Sorrow, Fun
    }

    [Serializable]
    public sealed class Binding
    {
        public Expression expression;
        public SkinnedMeshRenderer renderer;
        public string shape;
        [Range(0, 100)] public float weight = 100;
    }

    [HideInInspector] public int formatVersion = 2;
    public string modelName;
    public string author;
    public Texture2D thumbnail;
    public Binding[] bindings = Array.Empty<Binding>();
}
