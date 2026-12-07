using OneLastTime.Systems;
using TMPro;
using UnityEngine;

public class ReinaDialoguePanel : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text label;
    float hideAt;

    public float Show(string line, float seconds = 0f, AudioClip voice = null, bool waitForAdvance = false, AudioSource voiceSource = null, bool playCue = true)
    {
        if (voice)
            seconds = Mathf.Max(seconds, voice.length);
        hideAt = seconds > 0f && !waitForAdvance ? Time.time + seconds : float.PositiveInfinity;
        label.text = seconds <= 0f || waitForAdvance ? line + "\n<size=65%>Enter to continue</size>" : line;
        panel.SetActive(true);
        if (voice)
            AudioManager.PlayDialogue(voice, voiceSource);
        else if (playCue)
            AudioManager.Play(Sfx.DialogueCue);
        return seconds;
    }

    public void Hide() => panel.SetActive(false);

    void Update()
    {
        if (panel.activeSelf && Time.time >= hideAt)
            Hide();
    }
}
