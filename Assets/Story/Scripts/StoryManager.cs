using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs story mode. Put ONE of these in a story scene (the builder does). It plays each beat in order:
/// opening lines, then the objective (talk to someone, reach a place, earn mangos, load a scene), then
/// closing lines, then the next beat. Progress is saved after every beat so you can quit and continue.
///
/// Edit the story in the Inspector: Chapters > Beats. Nothing else needs code.
/// </summary>
public class StoryManager : MonoBehaviour
{
    public static StoryManager Instance { get; private set; }

    public List<StoryChapter> chapters = new List<StoryChapter>();
    public StoryDialogueUI ui;
    [Tooltip("Start over every time you press Play (handy while writing the story).")]
    public bool resetOnPlay = false;

    private const string ChapterKey = "story_chapter";
    private const string BeatKey = "story_beat";
    private const string MangoStartKey = "story_mango_start";

    private enum Phase { Opening, Objective, Closing, Done }

    private int chapterIndex;
    private int beatIndex;
    private Phase phase = Phase.Done;
    private int mangoStart;

    public StoryBeat CurrentBeat
    {
        get
        {
            if (chapterIndex < 0 || chapterIndex >= chapters.Count) return null;
            List<StoryBeat> beats = chapters[chapterIndex].beats;
            return beatIndex >= 0 && beatIndex < beats.Count ? beats[beatIndex] : null;
        }
    }

    private void Awake() { Instance = this; }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        MangoWallet.Changed -= OnMangosChanged;
    }

    private void Start()
    {
        if (ui == null) ui = FindFirstObjectByType<StoryDialogueUI>();
        if (resetOnPlay) ResetProgress();

        chapterIndex = PlayerPrefs.GetInt(ChapterKey, 0);
        beatIndex = PlayerPrefs.GetInt(BeatKey, 0);
        mangoStart = PlayerPrefs.GetInt(MangoStartKey, MangoWallet.Balance);
        MangoWallet.Changed += OnMangosChanged;

        BeginBeat(true);
    }

    public static void ResetProgress()
    {
        PlayerPrefs.SetInt(ChapterKey, 0);
        PlayerPrefs.SetInt(BeatKey, 0);
        PlayerPrefs.DeleteKey(MangoStartKey);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ flow

    private void BeginBeat(bool resuming)
    {
        StoryBeat beat = CurrentBeat;
        if (beat == null)
        {
            phase = Phase.Done;
            if (ui != null) ui.SetObjective("");
            if (chapterIndex >= chapters.Count && ui != null) ui.ShowBanner("To be continued...");
            return;
        }

        // Dialogue is not repeated when you come back from another scene in the middle of an objective.
        if (resuming && beat.objective != StoryObjectiveType.None && PlayerPrefs.GetInt("story_opened", 0) == 1)
        {
            EnterObjective(beat);
            return;
        }

        phase = Phase.Opening;
        PlayerPrefs.SetInt("story_opened", 1);
        Say(beat.speaker, beat.lines, () => EnterObjective(beat));
    }

    private void EnterObjective(StoryBeat beat)
    {
        if (beat.objective == StoryObjectiveType.None)
        {
            Finish(beat);
            return;
        }

        phase = Phase.Objective;
        if (ui != null) ui.SetObjective(beat.hint);

        if (beat.objective == StoryObjectiveType.LoadScene)
        {
            Finish(beat, beat.sceneName);
            return;
        }

        if (beat.objective == StoryObjectiveType.EarnMangos) CheckMangos();
    }

    private void Finish(StoryBeat beat, string thenLoad = null)
    {
        phase = Phase.Closing;
        if (ui != null) ui.SetObjective("");

        string speaker = string.IsNullOrEmpty(beat.afterSpeaker) ? beat.speaker : beat.afterSpeaker;
        Say(speaker, beat.afterLines, () =>
        {
            Advance();
            if (!string.IsNullOrEmpty(thenLoad)) LoadScene(thenLoad);
        });
    }

    private void Advance()
    {
        beatIndex++;
        if (chapterIndex < chapters.Count && beatIndex >= chapters[chapterIndex].beats.Count)
        {
            string finished = chapters[chapterIndex].title;
            chapterIndex++;
            beatIndex = 0;
            if (ui != null) ui.ShowBanner("Chapter complete: " + finished);
        }

        mangoStart = MangoWallet.Balance;
        PlayerPrefs.SetInt(ChapterKey, chapterIndex);
        PlayerPrefs.SetInt(BeatKey, beatIndex);
        PlayerPrefs.SetInt(MangoStartKey, mangoStart);
        PlayerPrefs.SetInt("story_opened", 0);
        PlayerPrefs.Save();

        BeginBeat(false);
    }

    private void Say(string speaker, string[] lines, System.Action done)
    {
        if (lines == null || lines.Length == 0 || ui == null)
        {
            done();
            return;
        }
        ui.Show(speaker, lines, done);
    }

    private static void LoadScene(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName)) SceneManager.LoadScene(sceneName);
        else Debug.LogWarning("Story: scene '" + sceneName + "' is not in Build Settings.");
    }

    // ------------------------------------------------------------------ events from the world

    public void NotifyNpc(string id)
    {
        StoryBeat beat = CurrentBeat;
        if (phase == Phase.Objective && beat != null && beat.objective == StoryObjectiveType.TalkToNpc && beat.targetId == id) Finish(beat);
    }

    public void NotifyTrigger(string id)
    {
        StoryBeat beat = CurrentBeat;
        if (phase == Phase.Objective && beat != null && beat.objective == StoryObjectiveType.ReachTrigger && beat.targetId == id) Finish(beat);
    }

    private void OnMangosChanged(int balance) { CheckMangos(); }

    private void CheckMangos()
    {
        StoryBeat beat = CurrentBeat;
        if (phase != Phase.Objective || beat == null || beat.objective != StoryObjectiveType.EarnMangos) return;
        if (MangoWallet.Balance - mangoStart >= beat.amount) Finish(beat);
    }
}
