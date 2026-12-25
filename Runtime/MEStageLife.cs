using System;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("MateEngine/ME Stage Life")]
public sealed class MEStageLife : MonoBehaviour
{
    public const string WorkshopTag = "DLC: Stage Life!";
    public const string BundleName = "stage.bundle";
    public const string PrefabName = "MEStageLife";

    [Serializable]
    public struct BakedSurface
    {
        public Renderer renderer;
        public int index;
        public Vector4 scaleOffset;
    }

    [Serializable]
    public struct BakedMap
    {
        public Texture2D color, direction, mask;
    }

    [HideInInspector] public Material skybox;
    [HideInInspector] public BakedSurface[] surfaces;
    [HideInInspector] public BakedMap[] maps;
    [HideInInspector] public LightmapsMode lightmapsMode;

    public static bool Supports(MonoBehaviour behaviour)
    {
        if (!behaviour) return false;
        if (behaviour is MEStageLife) return true;
        var assembly = behaviour.GetType().Assembly.GetName().Name;
        return assembly == "UnityEngine.UI" || assembly == "Unity.TextMeshPro";
    }
}
