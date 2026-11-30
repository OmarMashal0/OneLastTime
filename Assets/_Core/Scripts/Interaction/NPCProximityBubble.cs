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
        [SerializeField] private string[] dialogueLines;

        [Header("Timing")]
        [SerializeField] private float delayBetweenBubbles = 0.8f;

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

        IEnumerator ShowBubblesSequence()
        {
            var overlay = ConfrontationOverlay.Instance;
            if (overlay != null && dialogueLines != null && dialogueLines.Length > 0)
            {
                var renderer = GetComponent<SpriteRenderer>();
                foreach (string line in dialogueLines)
                {
                    if (!overlay.TryShowAmbientSubtitle(line, renderer != null ? renderer.sprite : null, this)) break;
                    yield return ConfrontationOverlay.WaitForAdvance(1.85f, owner: this);
                }
                overlay.HideAmbientSubtitle(this);
                dialogueRoutine = null;
                yield break;
            }

            if (speechBubbles == null) yield break;

            for (int i = 0; i < speechBubbles.Length; i++)
            {
                if (speechBubbles[i] != null)
                {
                    speechBubbles[i].SetActive(true);
                }

                if (delayBetweenBubbles > 0f && i < speechBubbles.Length - 1)
                {
                    yield return ConfrontationOverlay.WaitForAdvance(delayBetweenBubbles, owner: this);
                }
            }

            if (speechBubbles.Length > 0)
            {
                yield return ConfrontationOverlay.WaitForAdvance(2.5f, owner: this, onAdvance: HideAllBubbles);
            }
            dialogueRoutine = null;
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
