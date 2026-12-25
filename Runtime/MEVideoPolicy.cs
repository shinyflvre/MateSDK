using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Video;

public static class MEVideoPolicy
{
    const string Instructions = "Use an embedded Video Clip. Video URLs and file paths are not allowed in .ME content.";

    public static void ValidatePrefab(GameObject root)
    {
        var players = root.GetComponentsInChildren<VideoPlayer>(true);
        foreach (var player in players)
        {
            if (player.source != VideoSource.VideoClip || !string.IsNullOrEmpty(player.url))
                throw new InvalidDataException($"Video Player on '{player.name}' is blocked. Clear the URL and select Video Clip as the source. {Instructions}");
        }

        foreach (var pack in root.GetComponentsInChildren<MEAnimationPack>(true))
        {
            if (pack.replacements == null) continue;
            foreach (var item in pack.replacements) ValidateClip(item?.clip);
        }

        if (players.Length == 0) return;
        ValidateListeners(root);

        var checkedClips = new HashSet<AnimationClip>();
        foreach (var animator in root.GetComponentsInChildren<Animator>(true))
        {
            var controller = animator.runtimeAnimatorController;
            if (!controller) continue;
            foreach (var clip in controller.animationClips)
                if (checkedClips.Add(clip)) ValidateClip(clip);
        }
        foreach (var animation in root.GetComponentsInChildren<Animation>(true))
            foreach (AnimationState state in animation)
                if (checkedClips.Add(state.clip)) ValidateClip(state.clip);
    }

    public static void ValidateClip(AnimationClip clip)
    {
        if (!clip) return;
        foreach (var entry in clip.events)
            if (entry.functionName == "set_url")
                throw new InvalidDataException($"Animation '{clip.name}' changes a video URL. {Instructions}");
    }

    static void ValidateListeners(GameObject root)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!script) continue;
            if (script is EventTrigger trigger)
                foreach (var entry in trigger.triggers) ValidateEvent(entry?.callback);
            for (var type = script.GetType(); type != typeof(MonoBehaviour); type = type.BaseType)
            {
                foreach (var field in type.GetFields(flags))
                    if (typeof(UnityEventBase).IsAssignableFrom(field.FieldType))
                        ValidateEvent(field.GetValue(script) as UnityEventBase);
            }
        }
    }

    static void ValidateEvent(UnityEventBase evt)
    {
        if (evt == null) return;
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
        {
            if (evt.GetPersistentTarget(i) is VideoPlayer player && evt.GetPersistentMethodName(i) == "set_url")
                throw new InvalidDataException($"Remove the event that changes the video URL on '{player.name}'. {Instructions}");
        }
    }
}
