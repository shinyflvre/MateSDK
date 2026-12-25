using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;

internal sealed class MEPackageBuild : IDisposable
{
    internal const BuildTarget Target = BuildTarget.StandaloneWindows64;
    internal readonly string assets;
    readonly string staging;
    readonly string output;
    readonly string pending;
    readonly string id;
    readonly string payload;

    internal MEPackageBuild(string path, BuildTarget target = Target)
    {
        if (!string.Equals(Path.GetExtension(path), ".me", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a .me file.");
        if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
            throw new InvalidOperationException("Install Unity Build Support for " + target + ".");
        output = Path.GetFullPath(path);
        id = "MateExport_" + Guid.NewGuid().ToString("N");
        pending = output + "." + id;
        staging = Path.GetFullPath(Path.Combine("Library", id));
        payload = Path.Combine(staging, "Package");
        assets = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", id));
        if (string.IsNullOrEmpty(assets)) throw new IOException("Could not create temporary assets.");
    }

    internal string SavePrefab(GameObject copy, string name)
    {
        MEVideoPolicy.ValidatePrefab(copy);
        var path = assets + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(copy, path, out bool ok);
        if (!ok) throw new InvalidDataException("Unity could not save the export prefab. Check for missing scripts.");
        return path;
    }

    string Build(string[] files, BuildTarget target)
    {
        foreach (var file in files)
            if (file.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                MEVideoPolicy.ValidateClip(AssetDatabase.LoadAssetAtPath<AnimationClip>(file));
        Directory.CreateDirectory(staging);
        var build = new AssetBundleBuild { assetBundleName = "me_" + id.ToLowerInvariant(), assetNames = files };
        var result = BuildPipeline.BuildAssetBundles(staging, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
        var bundle = Path.Combine(staging, build.assetBundleName);
        if (!result || !File.Exists(bundle)) throw new IOException("Bundle build failed. See the Unity Console.");
        return bundle;
    }

    internal void Model(string prefab)
    {
        File.Copy(Build(new[] { prefab }, Target), pending);
        Publish();
    }

    [Serializable]
    sealed class Info
    {
        public string name, author, description, weblink, buildTarget, timestamp;
    }

    [Serializable]
    sealed class ModType { public string type; }

    internal void Mod(string prefab, string title, string author, string type, string description = "", string link = "", BuildTarget target = Target, string bundleName = "mod.bundle")
    {
        Json("modinfo.json", new Info { name = title, author = author, description = description, weblink = link,
            buildTarget = target.ToString(), timestamp = DateTime.UtcNow.ToString("O") });
        Json("mod_type.json", new ModType { type = type });
        Archive(bundleName, new[] { prefab }, target);
    }

    internal void Json(string file, object info)
    {
        Directory.CreateDirectory(payload);
        File.WriteAllText(Path.Combine(payload, file), JsonUtility.ToJson(info, true));
    }

    internal void Cover(string filename, byte[] contents)
    {
        Directory.CreateDirectory(payload);
        File.WriteAllBytes(Path.Combine(payload, filename), contents);
    }

    internal void Archive(string name, string[] files, BuildTarget target = Target)
    {
        Directory.CreateDirectory(payload);
        File.Copy(Build(files, target), Path.Combine(payload, name));
        ZipFile.CreateFromDirectory(payload, pending, System.IO.Compression.CompressionLevel.NoCompression, false);
        Publish();
    }

    void Publish()
    {
        if (File.Exists(output)) File.Replace(pending, output, null);
        else File.Move(pending, output);
    }

    public void Dispose()
    {
        if (File.Exists(pending)) File.Delete(pending);
        AssetDatabase.DeleteAsset(assets);
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
    }
}
