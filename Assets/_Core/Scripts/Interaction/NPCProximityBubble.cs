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
        [Tooltip("Full volume within this distance, silent beyond Silent Distance.")]
        [SerializeField] private float fullVolumeDistance = 4f;
        [SerializeField] private float silentDistance = 12f;
        private AudioSource voiceSource;
        private Transform player;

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
            voiceSource.clip = bubbleVoices[index];
            voiceSource.volume = voiceVolume * OneLastTime.UI.GameMenu.VoiceVolume;
            voiceSource.Play();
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
            if (voiceSource != null) voiceSource.Stop();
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

        void Update()
        {
            if (voiceSource == null || !voiceSource.isPlaying) return;
            if (player == null)
            {
                var movement = FindObjectOfType<PlayerMovement>();
                if (movement == null) return;
                player = movement.transform;
            }
            float distance = Vector2.Distance(player.position, transform.position);
            float nearness = 1f - Mathf.InverseLerp(fullVolumeDistance, silentDistance, distance);
            voiceSource.volume = voiceVolume * OneLastTime.UI.GameMenu.VoiceVolume * nearness * nearness;
        }

        bool IsPlayer(Collider2D other)
        {
            return other.CompareTag("Player") || other.GetComponentInParent<PlayerMovement>() != null;
        }
    }
}
