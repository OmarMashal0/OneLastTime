using UnityEngine;
using UnityEngine.EventSystems;

namespace Level3Bamboo
{
    // The "Skip" button for Level 3's dialogue sequences (Lab 8 style UI Button + Lab 9 dialogue).
    //
    // Update: the button is shown only while the tea talk (the NPC conversation) is playing.
    // Clicking it, or pressing Space, ends the current line and shows the next one (the talk closes after
    // the last line). The hallucination has no Skip button and ignores Space.
    // Skip(): called by the Button's On Click () list in the Inspector. The conversation keeps control:
    // it closes (and gives back the camera, lighting, music and Ryu's controls) only after its last line.
    public class DialogueSkipButton : MonoBehaviour
    {
        [Tooltip("The Skip button object. Hidden outside dialogue.")]
        public GameObject button;
        public TeaRestConversation teaConversation;
        [Header("Click sound")]
        public AudioSource clickSource;
        public AudioClip clickSound;

        void Update()
        {
            bool dialoguePlaying = teaConversation.Running;
            if (button.activeSelf != dialoguePlaying)
                button.SetActive(dialoguePlaying);
        }

        // Space = Skip, only while the tea talk is playing (and the game is not paused).
        // Checked in LateUpdate: the team's PlayerMovement has already read this frame's keys while Ryu was
        // still locked, so the same Space press cannot also make him jump.
        void LateUpdate()
        {
            if (teaConversation.Running && Time.timeScale > 0f && Input.GetKeyDown(KeyCode.Space))
                Skip();
        }

        public void Skip()
        {
            if (clickSource != null && clickSound != null)
                clickSource.PlayOneShot(clickSound, 0.5f);

            teaConversation.Skip();

            // Forget the clicked button, so pressing Space or Enter afterwards cannot "click" it again.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
