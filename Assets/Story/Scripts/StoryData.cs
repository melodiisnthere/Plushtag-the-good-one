using System;
using System.Collections.Generic;
using UnityEngine;

public enum StoryObjectiveType
{
    None,        // goes straight on after the opening lines
    TalkToNpc,   // walk up to the StoryNPC whose Id equals Target Id
    ReachTrigger,// enter the StoryTrigger whose Id equals Target Id
    EarnMangos,  // earn Amount mangos (counted from when the beat was reached, even across scenes)
    LoadScene,   // load Scene Name
}

/// <summary>One step of the story: opening lines, an objective, then closing lines.</summary>
[Serializable]
public class StoryBeat
{
    public string id = "beat";
    public string speaker = "Narrator";
    [Tooltip("Shown when this beat starts.")]
    [TextArea(1, 4)] public string[] lines = new string[0];

    [Header("Objective")]
    public StoryObjectiveType objective = StoryObjectiveType.None;
    public string targetId = "";
    public int amount = 0;
    public string sceneName = "";
    [Tooltip("Shown in the corner while this objective is active.")]
    public string hint = "";

    [Header("When the objective is done")]
    [Tooltip("Leave empty to use the same speaker.")]
    public string afterSpeaker = "";
    [TextArea(1, 4)] public string[] afterLines = new string[0];
}

[Serializable]
public class StoryChapter
{
    public string title = "Chapter";
    public List<StoryBeat> beats = new List<StoryBeat>();
}
