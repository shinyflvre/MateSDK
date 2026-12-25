using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;

public class MEModelExporter : EditorWindow
{
    [MenuItem("MateEngine/ME Model Exporter")]
    public static void ShowWindow() => MESDK.ShowWindow();

    internal static Texture2D Thumbnail(Texture2D input)
    {
        if (!input) return null;
        float ratio = Mathf.Min(1, 512f / Mathf.Max(input.width, input.height));
        int w = Mathf.Max(1, Mathf.RoundToInt(input.width * ratio));
        int h = Mathf.Max(1, Mathf.RoundToInt(input.height * ratio));
        return Thumbnail(input, w, h);
    }

    internal static Texture2D Thumbnail(Texture2D input, int w, int h)
    {
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var result = new Texture2D(w, h, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(input, rt);
            RenderTexture.active = rt;
            result.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            result.Apply();
            if (result.EncodeToPNG().Length >= 2 * 1024 * 1024)
                throw new InvalidDataException("Model Image exceeds the Workshop preview limit.");
            return result;
        }
        catch
        {
            DestroyImmediate(result);
            throw;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    internal static void Export(MEModelSetup setup, string output)
    {
        setup.RefreshVrm();
        setup.ScanPhysics();
        var error = setup.Issue();
        if (error != null) throw new InvalidOperationException(error);
        using var build = new MEPackageBuild(output);
        var copy = Prepare(setup);
        string prefab;
        try
        {
            copy.name = "__TempExport";
            var thumbnail = Thumbnail(setup.image);
            if (thumbnail) AssetDatabase.CreateAsset(thumbnail, build.assets + "/ModelImage.asset");
            setup.Write(copy, thumbnail);
            prefab = build.SavePrefab(copy, "__TempExport");
        }
        finally { DestroyImmediate(copy); }
        build.Model(prefab);
        CopyLocalVideos(setup.source, Path.GetDirectoryName(Path.GetFullPath(output)));
    }

    internal static GameObject EditableCopy(MEModelSetup setup, string path)
    {
        if (File.Exists(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a new prefab path in Assets. Existing prefabs are protected.");
        setup.ScanPhysics();
        var copy = Prepare(setup);
        try
        {
            copy.name = Path.GetFileNameWithoutExtension(path);
            setup.Write(copy, setup.image);
            var result = PrefabUtility.SaveAsPrefabAsset(copy, path, out bool ok);
            if (!ok || !result) throw new InvalidOperationException("Unity could not save the converted prefab.");
            return result;
        }
        finally { DestroyImmediate(copy); }
    }

    static GameObject Prepare(MEModelSetup setup)
    {
        var copy = Object.Instantiate(setup.source);
        try
        {
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            setup.Physics.Apply(setup.source, copy, setup.physicsChoice);
            foreach (var node in copy.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) > 0)
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(node.gameObject);
            foreach (var component in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!component) continue;
                string type = component.GetType().FullName;
                if (type == "VRC.SDK3.Avatars.Components.VRCAvatarDescriptor" || type == "VRCSDK2.VRC_AvatarDescriptor")
                    DestroyImmediate(component);
            }
            foreach (var component in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (component && (component.GetType().FullName == "VRC.Core.PipelineManager" ||
                    setup.Physics.Detected && component.GetType().FullName.StartsWith("VRC.", StringComparison.Ordinal)))
                    DestroyImmediate(component);
            copy.SetActive(true);
            copy.GetComponent<Animator>().enabled = true;
            return copy;
        }
        catch
        {
            DestroyImmediate(copy);
            throw;
        }
    }

    static void CopyLocalVideos(GameObject model, string directory)
    {
        foreach (var video in model.GetComponentsInChildren<VideoPlayer>(true))
        {
            if (video.source != VideoSource.Url || !File.Exists(video.url)) continue;
            var path = Path.Combine(directory, Path.GetFileName(video.url));
            if (File.Exists(path)) continue;
            try { File.Copy(video.url, path); }
            catch (IOException e) { Debug.LogWarning("Copy the external video manually. " + e.Message); }
        }
    }
}
