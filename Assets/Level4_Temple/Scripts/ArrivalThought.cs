using System.Collections;
using UnityEngine;

// Ryu's first line after the entrance collapses behind him: once the fade from
// the previous scene has lifted, he says the only way left is forward.
public class ArrivalThought : MonoBehaviour
{
    [SerializeField] TempleSubtitles subtitles;
    [SerializeField] string thought = "Only way is ahead.";
    [SerializeField, Tooltip("Seconds after the scene starts before the thought appears. Covers the fade-in from the previous scene.")]
    float delay = 1f;
    [SerializeField] float duration = 2.5f;

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delay));
        if (subtitles && !subtitles.Showing)
            subtitles.Show(this, thought, duration);
    }
}
