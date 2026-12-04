using UnityEngine;
using UnityEngine.UI;

public class TempleSubtitles : MonoBehaviour
{
    [SerializeField] Text caption;
    AudioSource voice;
    Object speaker;
    float hideAt;
    bool paused;

    public bool Showing => speaker != null;

    public float Show(Object source, string line, float seconds, AudioClip clip = null)
    {
        Hide(speaker);
        speaker = source;
        caption.text = line;
        caption.transform.parent.gameObject.SetActive(true);
        caption.enabled = true;
        if (clip)
        {
            if (!voice)
                voice = gameObject.AddComponent<AudioSource>();
            voice.clip = clip;
            voice.Play();
            seconds = clip.length;
        }
        hideAt = Time.time + seconds;
        return seconds;
    }

    void Update()
    {
        if (!Showing)
            return;
        if (voice && paused != (Time.timeScale == 0))
        {
            paused = Time.timeScale == 0;
            if (paused)
                voice.Pause();
            else
                voice.UnPause();
        }
        if (Time.time >= hideAt)
            Hide(speaker);
    }

    public void Hide(Object source)
    {
        if (source != speaker)
            return;
        if (voice)
            voice.Stop();
        caption.enabled = false;
        caption.transform.parent.gameObject.SetActive(false);
        speaker = null;
        paused = false;
    }

    void OnDisable()
    {
        if (caption)
            Hide(speaker);
    }
}
