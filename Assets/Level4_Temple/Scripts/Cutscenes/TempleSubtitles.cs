using System.Collections;
using TMPro;
using UnityEngine;

public class TempleSubtitles : MonoBehaviour
{
    [SerializeField] TMP_Text caption;
    AudioSource voice;
    Object speaker;
    float hideAt;
    bool paused;

    Transform holder;
    bool holderWasActive;
    Color captionColour;
    bool warming;

    public bool Showing => speaker != null;

    void Start()
    {
        if (!caption)
        {
            Debug.LogWarning("Assign the subtitle caption on the Canvas.", this);
            enabled = false;
            return;
        }
        StartCoroutine(WarmUp());
    }

    // Draws the caption once, invisibly, while the scene is still loading. The
    // first time TMP draws a text it builds its glyph mesh, makes a material
    // instance and reaches the shader for the first time, which costs a frame.
    // Paying that here means the first real line appears without a hitch.
    IEnumerator WarmUp()
    {
        warming = true;
        captionColour = caption.color;
        holder = caption.transform.parent;
        holderWasActive = !holder || holder.gameObject.activeSelf;
        if (holder)
            holder.gameObject.SetActive(true);

        Color clear = captionColour;
        clear.a = 0f;
        caption.color = clear;
        caption.text = " ";
        caption.enabled = true;
        caption.ForceMeshUpdate(true, true);

        yield return null; // let one frame render it

        EndWarmUp();
    }

    // Ends the warm-up frame whether or not it got to finish: the caption goes
    // back to its normal colour and empty text.
    void EndWarmUp()
    {
        if (!warming)
            return;
        warming = false;
        caption.text = string.Empty;
        caption.color = captionColour;
        caption.enabled = false;
        if (holder && !holderWasActive)
            holder.gameObject.SetActive(false);
    }

    public float Show(Object source, string line, float seconds, AudioClip clip = null)
    {
        if (!caption)
            return 0f;
        EndWarmUp();
        if (Showing)
            Hide(speaker);
        speaker = source;
        if (caption.text != line)
            caption.text = line;
        caption.transform.parent.gameObject.SetActive(true);
        caption.enabled = true;
        if (clip)
        {
            if (!voice)
                voice = gameObject.AddComponent<AudioSource>();
            OneLastTime.Systems.AudioManager.PlayDialogue(clip, voice);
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
        if (Time.time >= hideAt || (Time.timeScale > 0f && Input.GetKeyDown(KeyCode.Space)))
            Hide(speaker);
    }

    public void Hide(Object source)
    {
        if (!caption || source != speaker)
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
