using UnityEngine;
using UnityEngine.Playables;

[RequireComponent(typeof(PlayableDirector))]
public sealed class IntroDialogueSkip : MonoBehaviour
{
    [SerializeField] private Vector2[] dialogueTimes;
    private PlayableDirector director;

    private void Awake()
    {
        director = GetComponent<PlayableDirector>();
    }

    private void Update()
    {
        if (director.state != PlayState.Playing || Time.timeScale <= 0f ||
            !RyuDialoguePanel.AdvancePressed)
            return;

        double time = director.time;
        foreach (Vector2 line in dialogueTimes)
        {
            if (time < line.x || time >= line.y)
                continue;

            director.time = line.y + 0.001;
            director.Evaluate();
            return;
        }
    }
}
