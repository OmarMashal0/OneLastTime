using OneLastTime.Systems;
using TMPro;
using UnityEngine;

public class RyuDialoguePanel : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text label;

    public bool Showing => panel.activeSelf;

    public void Show(string line, bool waitForAdvance = false, AudioClip voice = null, AudioSource voiceSource = null)
    {
        label.text = waitForAdvance ? line + "\n<size=65%>Enter to continue</size>" : line;
        panel.SetActive(true);
        if (voice && voiceSource)
        {
            voiceSource.clip = voice;
            voiceSource.volume = OneLastTime.UI.GameMenu.SfxVolume;
            voiceSource.Play();
        }
        else if (voice)
            AudioManager.Play(voice);
        else
            AudioManager.Play(Sfx.DialogueCue);
    }

    public void Hide() => panel.SetActive(false);

    public static bool AdvancePressed =>
        Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space);
}
