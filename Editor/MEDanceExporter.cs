using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Serializable]
internal sealed class MEDanceExporter
{
    public AnimationClip dance;
    public AudioClip song;
    public string title;
    public string author;
    public Texture2D cover;
    public string mmdAuthor;

    [Serializable]
    sealed class Metadata
    {
        public string songName, songAuthor, mmdAuthor, songCover;
        public float songLength;
        public string placeholderClipName = "CUSTOM_DANCE";
    }

    internal string Issue()
    {
        if (!dance || dance.length <= 0 || !AssetDatabase.GetAssetPath(dance).EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
            return "Choose a .anim dance clip.";
        if (!song || song.length <= 0 || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(song))) return "Choose an imported Unity audio clip.";
        if (string.IsNullOrWhiteSpace(title)) return "Enter the song name.";
        if (string.IsNullOrWhiteSpace(author)) return "Enter the song author.";
        if (string.IsNullOrWhiteSpace(mmdAuthor)) return "Enter the motion author.";
        if (cover)
        {
            var ext = Path.GetExtension(AssetDatabase.GetAssetPath(cover)).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") return "Select a PNG or JPEG cover.";
        }
        return null;
    }

    internal void Draw(MESDK owner)
    {
        using (new EditorGUILayout.VerticalScope(MESDK.Panel))
        {
            MESDK.Heading("Dance and music");
            dance = (AnimationClip)EditorGUILayout.ObjectField("Dance Clip", dance, typeof(AnimationClip), false, GUILayout.Height(22));
            GUILayout.Space(5);
            EditorGUI.BeginChangeCheck();
            var newSong = (AudioClip)EditorGUILayout.ObjectField("Song Clip", song, typeof(AudioClip), false, GUILayout.Height(22));
            if (EditorGUI.EndChangeCheck())
            {
                if (newSong && (string.IsNullOrWhiteSpace(title) || song && title == song.name)) title = newSong.name;
                song = newSong;
            }
            if (dance && song && Mathf.Abs(dance.length - song.length) > 1)
                EditorGUILayout.HelpBox($"Dance {dance.length:0.0} s   /   Song {song.length:0.0} s. Check the duration before exporting.", MessageType.Info);
        }
        GUILayout.Space(9);
        using (owner.DetailsPanel())
        {
            using (new EditorGUILayout.VerticalScope())
            {
                MESDK.Heading("Song details");
                title = EditorGUILayout.TextField("Song Name", title, GUILayout.Height(22));
                GUILayout.Space(5);
                author = EditorGUILayout.TextField("Song Author", author, GUILayout.Height(22));
                GUILayout.Space(5);
                mmdAuthor = EditorGUILayout.TextField("MMD Author", mmdAuthor, GUILayout.Height(22));
                GUILayout.Label("Optional cover   ·   PNG or JPEG   ·   Scaled to 512 px maximum", EditorStyles.wordWrappedMiniLabel);
            }
            cover = owner.ImageField("Song Cover", cover);
        }
        owner.ExportButton(Issue(), "Export .ME Dance", title, Export);
    }

    internal void Export(string path)
    {
        string issue = Issue();
        if (issue != null) throw new InvalidOperationException(issue);
        using var build = new MEPackageBuild(path);
        var meta = new Metadata { songName = title.Trim(), songAuthor = author.Trim(), mmdAuthor = mmdAuthor.Trim(), songLength = song.length };
        if (cover)
        {
            var image = MEModelExporter.Thumbnail(cover);
            try
            {
                meta.songCover = "song_cover.png";
                build.Cover(meta.songCover, image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
        }
        build.Json("dance_meta.json", meta);
        build.Archive("dance.bundle", new[] { AssetDatabase.GetAssetPath(dance), AssetDatabase.GetAssetPath(song) });
    }
}
