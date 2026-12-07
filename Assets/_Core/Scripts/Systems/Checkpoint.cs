using System.Collections;
using UnityEngine;
using OneLastTime.Player;

namespace OneLastTime.Systems
{
    public class Checkpoint : MonoBehaviour
    {
        [Header("Checkpoint Settings")]
        public bool isDefaultOnStart = false;
        public Vector3 spawnOffset = Vector3.zero;

        [Header("Marker")]
        [SerializeField] private SpriteRenderer marker;
        [SerializeField] private Sprite dormantSprite;
        [SerializeField] private Sprite activeSprite;
        [SerializeField] private Sprite[] activeFrames;
        [SerializeField] private Sprite glowSprite;
        [SerializeField] private Animator activationAnimator;

        private bool activated;
        private Coroutine animationRoutine;
        private GameObject effects;

        public void SetActivated(bool active)
        {
            if (activated == active) return;
            activated = active;
            StopAnimation();
            if (marker == null) return;
            marker.sprite = active ? activeSprite : dormantSprite;
            if (active && activationAnimator != null)
                activationAnimator.SetTrigger("Ring");
            if (active && isActiveAndEnabled)
                animationRoutine = StartCoroutine(AnimateMarker());
        }

        private IEnumerator AnimateMarker()
        {
            effects = new GameObject("CheckpointLight");
            effects.transform.SetParent(marker.transform, false);
            SpriteRenderer glow = null;
            var sparks = new SpriteRenderer[8];
            if (glowSprite != null)
            {
                glow = CreateLight("Glow", marker.sortingOrder - 1);
                for (int i = 0; i < sparks.Length; i++)
                    sparks[i] = CreateLight("Ember", marker.sortingOrder + 1);
            }

            float elapsed = 0f;
            while (activated)
            {
                if (activeFrames != null && activeFrames.Length > 0)
                    marker.sprite = activeFrames[(int)(elapsed * 7f) % activeFrames.Length];

                Bounds bounds = marker.sprite.bounds;
                if (glow != null)
                {
                    float burst = Mathf.Clamp01(elapsed / 0.9f);
                    float size = elapsed < 0.9f ? 0.3f + burst * 2.2f : 0.95f + Mathf.Sin(elapsed * 3f) * 0.08f;
                    glow.transform.localPosition = bounds.center;
                    glow.transform.localScale = Vector3.one * (bounds.size.x * size / glowSprite.bounds.size.x);
                    float opacity = elapsed < 0.9f ? (1f - burst) * 0.5f : 0.12f;
                    glow.color = new Color(1f, 0.7f, 0.2f, opacity);
                    for (int i = 0; i < sparks.Length; i++)
                    {
                        float progress = Mathf.Repeat(elapsed * 0.6f + i / (float)sparks.Length, 1f);
                        float sway = Mathf.Sin(elapsed * 2f + i * 1.7f);
                        sparks[i].transform.localPosition = bounds.center + new Vector3(
                            sway * bounds.size.x * 0.42f,
                            (progress - 0.35f) * bounds.size.y, 0f);
                        sparks[i].transform.localScale = Vector3.one * (bounds.size.x / glowSprite.bounds.size.x) * (0.025f + 0.008f * Mathf.Sin(elapsed * 5f + i));
                        sparks[i].color = new Color(1f, 0.78f, 0.3f, Mathf.Sin(progress * Mathf.PI) * 0.9f);
                    }
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private SpriteRenderer CreateLight(string name, int order)
        {
            var light = new GameObject(name).AddComponent<SpriteRenderer>();
            light.transform.SetParent(effects.transform, false);
            light.sprite = glowSprite;
            light.sharedMaterial = marker.sharedMaterial;
            light.sortingLayerID = marker.sortingLayerID;
            light.sortingOrder = order;
            return light;
        }

        private void StopAnimation()
        {
            if (animationRoutine != null) StopCoroutine(animationRoutine);
            animationRoutine = null;
            if (effects != null) Destroy(effects);
        }

        private void OnDisable()
        {
            StopAnimation();
        }

        private void OnEnable()
        {
            if (activated && marker != null)
                animationRoutine = StartCoroutine(AnimateMarker());
        }

        public Vector3 SpawnPosition => transform.position + spawnOffset;

        void Start()
        {
            if (isDefaultOnStart && CheckpointManager.Instance != null)
            {
                CheckpointManager.Instance.SetCheckpoint(this);
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (IsPlayer(other))
            {
                if (CheckpointManager.Instance != null)
                {
                    CheckpointManager.Instance.SetCheckpoint(this);
                    Debug.Log("Activated Checkpoint " + gameObject.name + " at " + SpawnPosition);
                }
            }
        }

        bool IsPlayer(Collider2D other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player")) return true;
            if (other.transform.root != null && other.transform.root.CompareTag("Player")) return true;
            if (other.GetComponentInParent<PlayerMovement>() != null) return true;
            if (other.GetComponentInParent<PlayerHealth>() != null) return true;
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(SpawnPosition, 0.4f);
        }
    }
}
