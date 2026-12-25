using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("")]
public partial class MEVoicePack : MonoBehaviour
{
    [Header("Drag Sounds")]
    public List<AudioClip> dragStartClip = new();
    public List<AudioClip> dragStopClip = new();

    [Header("Reaction Sounds")]
    public List<PetRegionOverride> petRegionOverrides = new();

    [Header("Macaroon Sounds")]
    public AudioClip bubbleEnableClip;
    public AudioClip bubbleDisableClip;

    [Header("Event Message Sounds")]
    public AudioClip randomStreamClip;

    [Header("Alarm Sounds")]
    public List<AudioClip> bigScreenAlarmClips = new();
    public AudioClip bigScreenStreamClip;

    [Header("Chatbot Sounds")]
    public AudioClip chatBotStreamClip;

    [Header("Minecraft Sounds")]
    public AudioClip minecraftStreamClip;

    [Header("Ui Sounds")]
    public List<AudioClip> menuStartupClips = new();
    public List<AudioClip> menuOpenClips = new();
    public List<AudioClip> menuCloseClips = new();
    public List<AudioClip> menuButtonClips = new();
    public List<AudioClip> menuToggleClips = new();
    public List<AudioClip> menuSliderClips = new();
    public List<AudioClip> menuDropdownClips = new();

    [Header("Options")]
    public bool applyOnEnable = true;
    public bool revertOnDisable = false;
    public bool autoWatchForNewHandlers = true;
    public bool autoBindAnimator = true;
    public bool fixEmptyStateWhitelist = true;
    [Range(0.1f, 5f)] public float watchInterval = 0.5f;

    public enum MappingMode { ReplaceAll, MatchExistingCount_Cycle }

    [System.Serializable]
    public class PetRegionOverride
    {
        public string regionName;
        public int fallbackRegionIndex = -1;
        public bool overrideVoiceClips = true;
        public MappingMode voiceMapping = MappingMode.MatchExistingCount_Cycle;
        public List<AudioClip> voiceClips = new();
        public bool overrideLayeredClips = true;
        public MappingMode layeredMapping = MappingMode.MatchExistingCount_Cycle;
        public List<AudioClip> layeredClips = new();
    }
}
