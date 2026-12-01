using System.Collections;
using UnityEngine;
using OneLastTime.UI;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(Collider2D))]
    public class NPCProximityBubble : MonoBehaviour
    {
        [Header("Speech Bubbles")]
        [SerializeField] private GameObject[] speechBubbles;
        [Tooltip("Spoken line for each bubble, same order as Speech Bubbles.")]
        [SerializeField] private AudioClip[] bubbleVoices;
        [Range(0f, 1f)]
        [SerializeField] private float voiceVolume = 0.9f;
        private AudioSource voiceSource;

        [Header("Timing")]
        [SerializeField] private float delayBetweenBubbles = 0.8f;
        [SerializeField] private float bubbleHoldDuration = 3.5f;

        [Header("Trigger Settings")]
        [SerializeField] private bool stayActiveOnceTriggered = true;

        private Coroutine dialogueRoutine;
        private bool hasTriggered;

        void Start()
        {
            HideAllBubbles();

            var col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (hasTriggered && stayActiveOnceTriggered) return;

            if (IsPlayer(other))
            {
                hasTriggered = true;
                if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
                dialogueRoutine = StartCoroutine(ShowBubblesSequence());

                if (stayActiveOnceTriggered)
                {
                    var col = GetComponent<Collider2D>();
                    if (col != null) col.enabled = false;
                }
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (stayActiveOnceTriggered) return;

            if (IsPlayer(other))
            {
                if (dialogueRoutine != null)
                {
                    StopCoroutine(dialogueRoutine);
                    dialogueRoutine = null;
                }
                HideAllBubbles();
            }
        }

        // the villagers chat in their own speech bubbles above their heads: no dialogue box, no cinema bars
        IEnumerator ShowBubblesSequence()
        {
            if (speechBubbles == null) yield break;

            for (int i = 0; i < speechBubbles.Length; i++)
            {
                if (speechBubbles[i] != null) speechBubbles[i].SetActive(true);
                float spoken = PlayBubbleVoice(i);
                if (i < speechBubbles.Length - 1)
                    yield return new WaitForSeconds(Mathf.Max(delayBetweenBubbles, spoken + 0.2f));
            }

            yield return new WaitForSeconds(bubbleHoldDuration);
            HideAllBubbles();
            dialogueRoutine = null;
        }

        float PlayBubbleVoice(int index)
        {
            if (bubbleVoices == null || index >= bubbleVoices.Length || bubbleVoices[index] == null) return 0f;
            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
                voiceSource.spatialBlend = 0f;
            }
            voiceSource.PlayOneShot(bubbleVoices[index], voiceVolume * OneLastTime.UI.GameMenu.VoiceVolume);
            return bubbleVoices[index].length;
        }

        public void StopAndDisablePermanently()
        {
            if (dialogueRoutine != null)
            {
                StopCoroutine(dialogueRoutine);
                dialogueRoutine = null;
            }
            StopAllCoroutines();
            HideAllBubbles();
            hasTriggered = true;
            enabled = false;

            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = false;
        }

        public void HideAllBubbles()
        {
            var overlay = ConfrontationOverlay.Instance;
            if (overlay != null)
            {
                overlay.HideAdvanceButton(this);
                overlay.HideAmbientSubtitle(this);
            }
            if (speechBubbles == null) return;
            foreach (var bubble in speechBubbles)
            {
                if (bubble != null)
                {
                    bubble.SetActive(false);
                }
            }
        }

        void OnDisable()
        {
            var overlay = ConfrontationOverlay.Instance;
            if (overlay != null)
            {
                overlay.HideAdvanceButton(this);
                overlay.HideAmbientSubtitle(this);
            }
        }

        bool IsPlayer(Collider2D other)
        {
            return other.CompareTag("Player") || other.GetComponentInParent<PlayerMovement>() != null;
        }
    }
}
