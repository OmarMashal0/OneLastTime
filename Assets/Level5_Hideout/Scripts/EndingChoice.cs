using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[RequireComponent(typeof(PlayableDirector))]
public sealed class EndingChoice : MonoBehaviour
{
    [SerializeField] private GameObject choices;
    [SerializeField] private GameObject skipButton;
    [SerializeField] private float decisionTime;
    [SerializeField] private float spareTime;
    [SerializeField] private float killTime;
    [SerializeField] private float reunionTime;
    [SerializeField] private GameObject yamiTimelineActor;
    [SerializeField] private GameObject yamiSparedPose;

    private PlayableDirector director;
    private bool waiting;
    private bool chosen;
    private bool spared;

    private void Awake()
    {
        director = GetComponent<PlayableDirector>();
        choices.SetActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (!chosen && !waiting && director.time >= decisionTime)
        {
            ShowChoice();
        }
        else if (spared && director.time >= killTime - 0.15)
        {
            spared = false;
            Seek(reunionTime);
        }

        if (!waiting && director.state == PlayState.Playing && Time.timeScale > 0f &&
            RyuDialoguePanel.AdvancePressed)
            SkipLine();
    }

    public void SkipToChoice()
    {
        if (!waiting && !chosen)
            ShowChoice();
    }

    public void Spare() => Choose(true);
    public void Kill() => Choose(false);

    private void ShowChoice()
    {
        waiting = true;
        director.Pause();
        Seek(decisionTime);
        skipButton.SetActive(false);
        choices.SetActive(true);
    }

    private void SkipLine()
    {
        if (!(director.playableAsset is TimelineAsset timeline))
            return;

        double time = director.time;
        foreach (TrackAsset track in timeline.GetOutputTracks())
        {
            if (!(track is AudioTrack) || !track.name.EndsWith(" VO", StringComparison.Ordinal))
                continue;

            foreach (TimelineClip clip in track.GetClips())
            {
                if (time < clip.start || time >= clip.end)
                    continue;

                Seek(clip.end + 0.001);
                return;
            }
        }
    }

    private void Choose(bool spare)
    {
        if (!waiting || chosen)
            return;

        chosen = true;
        spared = spare;
        choices.SetActive(false);
        if (spare)
        {
            yamiTimelineActor.SetActive(false);
            yamiSparedPose.SetActive(true);
        }
        Seek(spare ? spareTime : killTime);
        director.Resume();
    }

    private void Seek(double time)
    {
        director.time = Math.Min(time, director.duration);
        director.Evaluate();
    }
}
