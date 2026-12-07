using System.Collections;
using UnityEngine;
using OneLastTime.Player;
using OneLastTime.Systems;
using OneLastTime.UI;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(Collider2D))]
    public class SwordDisplayCase : MonoBehaviour
    {
        [Header("Interaction")]
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private GameObject interactionPrompt;
        [SerializeField] private InteractionPromptView promptView;
        [SerializeField] private float interactDistance = 2.8f;

        [Header("Dialogue Content")]
        [TextArea(2, 3)]
        [SerializeField] private string dialogueText = "My katana... locked behind glass. The key must be somewhere in this museum.";
        [TextArea(2, 3)]
        [SerializeField] private string hasKeyDialogue = "The lock gives way. Come back to me, old friend.";
        [SerializeField] private float dialogueDuration = 2.8f;

        [Header("State")]
        [SerializeField] private bool hasInspectedOnce = false;
        [SerializeField] private bool katanaRestored = false;

        [Header("Restored Display Case")]
        [SerializeField] private Sprite openedCaseSprite;

        [Header("Target Guard")]
        [SerializeField] private Enemies.MuseumGuard targetGuard;

        [Header("Bullet Parry")]
        [SerializeField] private AudioClip bulletCutSound;
        [SerializeField, Range(0.8f, 2f)] private float parryWindow = 1.2f;
        [SerializeField] private Checkpoint parryCheckpoint;
        [SerializeField, Range(0.05f, 0.5f)] private float parrySlowMotion = 0.12f;
        [SerializeField, Range(0.05f, 0.4f)] private float cutFrameTime = 0.17f;   // seconds per frame of Ryu's cut (normal attacks use 0.075)

        [Header("Music")]
        [SerializeField] private AudioClip swordRestoredMusic;

        [Header("Camera Settings")]
        [SerializeField] private float zoomedOrthoSize = 4.4f;
        [SerializeField] private float normalOrthoSize = 5.0f;
        [SerializeField] private float zoomDuration = 0.4f;
        [SerializeField] private Vector3 cameraFocusOffset = new Vector3(0f, -0.9f, 0f);

        [Header("UI Reference")]
        [SerializeField] private KeyCollectionHUD keyHUD;

        private bool playerInRange;
        private bool isInspecting;
        private Transform playerTransform;
        private PlayerMovement playerMovement;
        private GameObject parryEffects;
        private float previousTimeScale;
        private float previousFixedDeltaTime;
        private bool parrySlowedTime;
        private bool parrySucceeded;

        public bool KatanaRestored => katanaRestored;

        void Awake()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;

            if (promptView == null)
            {
                promptView = GetComponentInChildren<InteractionPromptView>(true);
            }

            if (interactionPrompt == null && promptView != null)
            {
                interactionPrompt = promptView.gameObject;
            }

            HidePrompt(true);

            keyHUD = FindKeyHUD();

            if (openedCaseSprite == null)
            {
                var allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
                if (allSprites != null)
                {
                    openedCaseSprite = System.Array.Find(allSprites, s => s != null && s.name.Contains("Display Case with Keyhole"));
                }
            }
        }

        void Start()
        {
            FindPlayer();

            if (katanaRestored)
            {
                var sr = GetComponent<SpriteRenderer>();
                if (sr != null && openedCaseSprite != null)
                {
                    sr.sprite = openedCaseSprite;
                }
                var col = GetComponent<Collider2D>();
                if (col != null) col.enabled = false;
                HidePrompt(true);
            }
        }

        void Update()
        {
            if (katanaRestored || isInspecting) return;

            if (playerTransform == null)
            {
                FindPlayer();
                if (playerTransform == null) return;
            }

            if (playerMovement != null && !playerMovement.canMove)
            {
                HidePrompt(true);
                playerInRange = false;
                return;
            }

            float dist = Vector2.Distance(transform.position, playerTransform.position);
            bool inRange = dist <= interactDistance;

            if (inRange && !playerInRange)
            {
                playerInRange = true;
                ShowPrompt();
            }
            else if (!inRange && playerInRange)
            {
                playerInRange = false;
                HidePrompt(false);
            }

            if (playerInRange && OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Interact))
            {
                StartCoroutine(InspectSequence());
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (katanaRestored || isInspecting) return;
            if (IsPlayer(other))
            {
                playerInRange = true;
                ShowPrompt();
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (katanaRestored || isInspecting) return;
            if (IsPlayer(other))
            {
                playerInRange = false;
                HidePrompt(false);
            }
        }

        IEnumerator InspectSequence()
        {
            if (katanaRestored) yield break;

            isInspecting = true;
            HidePrompt(true);

            keyHUD = FindKeyHUD();

            if (openedCaseSprite == null)
            {
                var allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
                if (allSprites != null)
                {
                    openedCaseSprite = System.Array.Find(allSprites, s => s != null && s.name.Contains("Display Case with Keyhole"));
                }
            }

            bool hasKey = (keyHUD != null && keyHUD.HasKey);

            if (hasKey)
            {
                yield return StartCoroutine(RestoreKatanaSequence());
            }
            else
            {
                yield return StartCoroutine(LockedInspectSequence());
            }

            isInspecting = false;
        }

        IEnumerator LockedInspectSequence()
        {
            FreezePlayer(true);

            var cam = Camera.main;
            CameraFollow camFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (camFollow != null)
            {
                camFollow.FocusOnTarget(transform, cameraFocusOffset);
                StartCoroutine(camFollow.ZoomTo(zoomedOrthoSize, zoomDuration));
            }

            var overlay = ConfrontationOverlay.Instance;
            if (overlay != null)
            {
                StartCoroutine(overlay.FadeVignette(0.6f, zoomDuration));
                overlay.ShowDirectSubtitle(dialogueText);
            }

            // show key badge on first inspect
            if (!hasInspectedOnce)
            {
                hasInspectedOnce = true;
                if (keyHUD != null)
                {
                    keyHUD.gameObject.SetActive(true);
                    keyHUD.ShowBadge(0);
                }
            }

            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration + 0.4f, OneLastTime.GameInput.Interact);

            if (overlay != null)
            {
                yield return overlay.FadeOutSubtitle(0.3f);
                StartCoroutine(overlay.FadeVignette(0f, zoomDuration));
            }

            if (camFollow != null)
            {
                camFollow.ClearFocus();
                StartCoroutine(camFollow.ZoomTo(normalOrthoSize, zoomDuration));
            }

            FreezePlayer(false);
        }

        IEnumerator RestoreKatanaSequence()
        {
            if (parryCheckpoint != null && CheckpointManager.Instance != null)
                CheckpointManager.Instance.SetCheckpoint(parryCheckpoint);
            Sprite closedSprite = GetComponent<SpriteRenderer>().sprite;
            parrySucceeded = false;
            FreezePlayer(true);

            var cam = Camera.main;
            CameraFollow camFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (camFollow != null)
            {
                camFollow.FocusOnTarget(transform, cameraFocusOffset);
                StartCoroutine(camFollow.ZoomTo(zoomedOrthoSize, zoomDuration));
            }

            // first the hud is removed
            if (keyHUD != null)
            {
                keyHUD.gameObject.SetActive(false);
            }
            if (KeyCollectionHUD.Instance != null)
            {
                KeyCollectionHUD.Instance.gameObject.SetActive(false);
            }

            // show text
            var overlay = ConfrontationOverlay.Instance;
            if (overlay != null)
            {
                overlay.DramaticLetterbox = true;
                StartCoroutine(overlay.FadeVignette(0.6f, zoomDuration));
                overlay.ShowDirectSubtitle(hasKeyDialogue);
            }

            var attack = playerTransform != null ? playerTransform.GetComponent<PlayerAttack>() : null;
            if (attack == null) attack = FindObjectOfType<PlayerAttack>();
            if (attack == null && playerTransform != null)
            {
                attack = playerTransform.gameObject.AddComponent<PlayerAttack>();
            }

            if (targetGuard != null && playerTransform != null)
            {
                yield return StageParry(camFollow);
                targetGuard.ReactToSwordPickup(playerTransform);
            }

            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration + 0.4f, OneLastTime.GameInput.Interact);
            while (targetGuard != null && targetGuard.IsReactingToSwordPickup)
            {
                yield return null;
            }

            if (overlay != null)
            {
                yield return overlay.FadeOutSubtitle(0.2f);
                yield return overlay.FadeVignette(0f, 0.15f);
            }

            var sr = GetComponent<SpriteRenderer>();
            if (sr != null && openedCaseSprite != null) sr.sprite = openedCaseSprite;

            if (targetGuard != null && attack != null && playerTransform != null &&
                targetGuard.CurrentState == Enemies.MuseumGuard.GuardState.Aiming)
            {
                yield return PlayBulletParry(attack, overlay != null ? overlay.OverlayAudioSource : null);
            }

            if (!parrySucceeded)
            {
                if (sr != null) sr.sprite = closedSprite;
                if (camFollow != null)
                {
                    camFollow.ClearFocus();
                    StartCoroutine(camFollow.ZoomTo(normalOrthoSize, zoomDuration));
                }
                var health = playerTransform.GetComponent<PlayerHealth>();
                if (health != null) health.TakeFatalHit(playerTransform.position);
                yield break;
            }

            katanaRestored = true;
            OneLastTime.PlayerProgression.AwardXP(50, "museum.sword");
            yield return KatanaReclaimedMoment(camFollow, overlay);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayMusic(swordRestoredMusic);

            if (targetGuard != null) targetGuard.Surrender();

            // player cannot inspect it again
            HidePrompt(true);
            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = false;

            // allow player to hit using attacks (katana restored!)
            if (attack != null)
            {
                attack.UnlockAttacks();
            }

            if (camFollow != null)
            {
                camFollow.ClearFocus();
                StartCoroutine(camFollow.ZoomTo(normalOrthoSize, zoomDuration));
            }

            FreezePlayer(false);
        }

        // the "he has it" beat: a hit-stop, the blade's ring and a heavy shake
        IEnumerator KatanaReclaimedMoment(CameraFollow camFollow, ConfrontationOverlay overlay)
        {
            float scale = Time.timeScale;
            Time.timeScale = 0f;
            var shing = Resources.Load<AudioClip>("Audio/menu_confirm");
            if (overlay != null && overlay.OverlayAudioSource != null && shing != null)
                overlay.OverlayAudioSource.PlayOneShot(shing, 1f);
            yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(0.14f);
            Time.timeScale = scale;
            if (camFollow != null) StartCoroutine(camFollow.Shake(0.55f, 0.38f));
            yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(0.4f);
        }

        IEnumerator StageParry(CameraFollow cameraFollow)
        {
            Vector3 start = playerTransform.position;
            Vector3 guardPosition = targetGuard.transform.position;
            float side = start.x < guardPosition.x ? -1f : 1f;
            Vector3 spot = start;
            spot.x = guardPosition.x + side * Mathf.Max(3.6f, Mathf.Abs(start.x - guardPosition.x));
            if (cameraFollow != null)
            {
                Vector3 center = (spot + guardPosition) * 0.5f + Vector3.up * 1.2f;
                cameraFollow.FocusOnTarget(transform, center - transform.position);
            }

            if (spot.x != start.x)
            {
                var body = playerTransform.GetComponent<Rigidbody2D>();
                float elapsed = 0f;
                while (elapsed < 0.28f)
                {
                    elapsed += Time.deltaTime;
                    float x = Mathf.Lerp(start.x, spot.x, Mathf.SmoothStep(0f, 1f, elapsed / 0.28f));
                    Vector3 position = playerTransform.position;
                    position.x = x;
                    if (body != null) body.position = position;
                    else playerTransform.position = position;
                    yield return null;
                }
            }

            Vector3 scale = playerTransform.localScale;
            scale.x = Mathf.Abs(scale.x) * -side;
            playerTransform.localScale = scale;
        }

        const float ParryBulletScale = 0.5f;

        IEnumerator PlayBulletParry(PlayerAttack attack, AudioSource audioSource)
        {
            Sprite shot = targetGuard.ShotSprite;
            if (shot == null) yield break;

            Vector3 origin = targetGuard.ShotOrigin;
            Vector3 playerTarget = playerTransform.position + Vector3.up;
            var playerCollider = playerTransform.GetComponent<Collider2D>();
            if (playerCollider != null) playerTarget = playerCollider.bounds.center + Vector3.up * 0.25f;
            playerTarget.z = origin.z;
            Vector3 cutPoint = Vector3.Lerp(origin, playerTarget, 0.5f);
            Vector3 direction = (cutPoint - origin).normalized;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion facing = Quaternion.Euler(0f, 0f, angle);
            Vector3 windupStart = Vector3.Lerp(origin, cutPoint, 0.73f);

            parryEffects = new GameObject("Bullet Parry Effects");
            var bullet = MakeParrySprite("Cinematic Bullet", shot, origin);
            bullet.transform.rotation = facing;
            bullet.transform.localScale = Vector3.one * ParryBulletScale;
            Sprite pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.one * 0.5f, 1f);
            var tracer = MakeParrySprite("Bullet Streak", pixel, origin);
            tracer.color = new Color(1f, 0.59f, 0.23f, 0.48f);
            tracer.transform.rotation = facing;
            tracer.transform.localScale = new Vector3(0.32f, 0.025f, 1f);
            tracer.sortingOrder = bullet.sortingOrder - 1;
            tracer.enabled = false;

            Rect rect = shot.rect;
            float split = Mathf.Floor(rect.height * 0.5f);
            Sprite lower = Sprite.Create(shot.texture, new Rect(rect.x, rect.y, rect.width, split), Vector2.one * 0.5f, shot.pixelsPerUnit);
            Sprite upper = Sprite.Create(shot.texture, new Rect(rect.x, rect.y + split, rect.width, rect.height - split), Vector2.one * 0.5f, shot.pixelsPerUnit);

            previousTimeScale = Time.timeScale;
            previousFixedDeltaTime = Time.fixedDeltaTime;
            parrySlowedTime = true;
            Time.timeScale = previousTimeScale * parrySlowMotion;
            Time.fixedDeltaTime = previousFixedDeltaTime * parrySlowMotion;

            try
            {
                StartCoroutine(targetGuard.FireSwordPickupShot());
                var overlay = ConfrontationOverlay.Instance;
                if (overlay != null) overlay.ShowParryPrompt(true);
                float elapsed = 0f;
                bool pressed = false;
                while (elapsed < Mathf.Max(0.8f, parryWindow))
                {
                    elapsed += OneLastTime.UI.GameMenu.GameplayDeltaTime;
                    bullet.transform.position = Vector3.Lerp(origin, windupStart, elapsed / 0.68f);
                    tracer.transform.position = bullet.transform.position - direction * 0.16f;
                    tracer.enabled = elapsed >= 0.10f;
                    if (OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Attack))
                    {
                        pressed = true;
                        if (overlay != null) overlay.PressParryPrompt();
                    }
                    if (pressed && elapsed >= 0.68f) break;
                    yield return null;
                }
                if (!pressed)
                {
                    if (overlay != null) overlay.ShowParryPrompt(false);
                    for (float time = 0f; time < 0.18f; time += OneLastTime.UI.GameMenu.GameplayDeltaTime)
                    {
                        bullet.transform.position = Vector3.Lerp(windupStart, playerTarget, time / 0.18f);
                        tracer.transform.position = bullet.transform.position - direction * 0.16f;
                        yield return null;
                    }
                    yield break;
                }

                bool slashSoundPlayed = false;
                Coroutine fragments = null;
                yield return attack.PlayParrySlash(progress =>
                {
                    bullet.transform.position = Vector3.Lerp(windupStart, cutPoint, progress);
                    tracer.transform.position = bullet.transform.position - direction * 0.16f;
                    if (progress >= 0.66f && !slashSoundPlayed)
                    {
                        slashSoundPlayed = true;
                        if (audioSource != null && bulletCutSound != null) StartCoroutine(PlayCutWithEcho(audioSource));
                    }
                }, () =>
                {
                    if (!slashSoundPlayed && audioSource != null && bulletCutSound != null)
                    {
                        StartCoroutine(PlayCutWithEcho(audioSource));
                    }
                    parrySucceeded = true;
                    if (overlay != null)
                    {
                        overlay.SliceParryPrompt();
                        overlay.DramaticLetterbox = false;   // katana in hand: the bars snap back
                    }
                    bullet.enabled = false;
                    tracer.enabled = false;
                    attack.MarkWallCut(cutPoint + Vector3.up * 1.15f, 2.2f);
                    fragments = StartCoroutine(ScatterBulletFragments(upper, lower, pixel, cutPoint, direction, angle));
                }, cutFrameTime);

                if (fragments != null) yield return fragments;
            }
            finally
            {
                EndParry();
                Destroy(upper);
                Destroy(lower);
                Destroy(pixel);
            }
        }

        // the cut rings out and comes back off the museum walls a few times, quieter each time
        IEnumerator PlayCutWithEcho(AudioSource source)
        {
            float[] volumes = { 0.9f, 0.6f, 0.42f, 0.3f, 0.2f, 0.13f, 0.08f };
            for (int i = 0; i < volumes.Length; i++)
            {
                if (source == null) yield break;
                source.PlayOneShot(bulletCutSound, volumes[i]);
                yield return OneLastTime.UI.GameMenu.WaitGameplayRealtime(0.28f);
            }
        }

        SpriteRenderer MakeParrySprite(string label, Sprite sprite, Vector3 position)
        {
            var effect = new GameObject(label);
            effect.transform.SetParent(parryEffects.transform, false);
            effect.transform.position = position;
            var renderer = effect.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = "ground";
            renderer.sortingOrder = 52;
            return renderer;
        }

        IEnumerator ScatterBulletFragments(Sprite upper, Sprite lower, Sprite pixel, Vector3 cutPoint, Vector3 direction, float angle)
        {
            var top = MakeParrySprite("Upper Bullet Half", upper, cutPoint);
            var bottom = MakeParrySprite("Lower Bullet Half", lower, cutPoint);
            top.transform.localScale = bottom.transform.localScale = Vector3.one * ParryBulletScale;

            var sparks = new SpriteRenderer[7];
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i] = MakeParrySprite("Parry Spark", pixel, cutPoint);
                sparks[i].transform.rotation = Quaternion.Euler(0f, 0f, i * 360f / sparks.Length);
            }

            float elapsed = 0f;
            while (elapsed < 0.62f)
            {
                float progress = elapsed / 0.62f;
                Vector3 travel = direction * (0.12f + 1.65f * progress);
                top.transform.position = cutPoint + travel + Vector3.up * (0.09f + 0.83f * progress);
                bottom.transform.position = cutPoint + travel - Vector3.up * (0.09f + 0.68f * progress);
                top.transform.rotation = Quaternion.Euler(0f, 0f, angle + 235f * progress);
                bottom.transform.rotation = Quaternion.Euler(0f, 0f, angle - 205f * progress);
                top.color = bottom.color = new Color(1f, 1f, 1f, 1f - Mathf.InverseLerp(0.45f, 1f, progress));

                float sparkLife = 1f - Mathf.Clamp01(elapsed / 0.26f);
                for (int i = 0; i < sparks.Length; i++)
                {
                    var spark = sparks[i];
                    spark.transform.position = cutPoint + spark.transform.right * (0.16f + 0.73f * (1f - sparkLife));
                    spark.transform.localScale = new Vector3((i == 0 ? 0.48f : 0.28f) * sparkLife, 0.07f * sparkLife, 1f);
                    spark.color = new Color(1f, i % 2 == 0 ? 0.88f : 0.60f, 0.28f, sparkLife);
                }

                yield return null;
                elapsed += OneLastTime.UI.GameMenu.GameplayDeltaTime;
            }
        }

        void OnDisable()
        {
            EndParry();
        }

        void EndParry()
        {
            if (ConfrontationOverlay.Instance != null)
            {
                ConfrontationOverlay.Instance.ShowParryPrompt(false);
                ConfrontationOverlay.Instance.DramaticLetterbox = false;
            }
            if (parrySlowedTime)
            {
                Time.timeScale = previousTimeScale;
                Time.fixedDeltaTime = previousFixedDeltaTime;
                parrySlowedTime = false;
            }
            if (parryEffects != null) Destroy(parryEffects);
        }

        void FreezePlayer(bool freeze)
        {
            if (playerMovement == null) FindPlayer();
            if (playerMovement != null) playerMovement.canMove = !freeze;

            if (freeze && playerTransform != null)
            {
                var rb = playerTransform.GetComponentInParent<Rigidbody2D>();
                if (rb != null) rb.velocity = Vector2.zero;
            }
        }

        void ShowPrompt()
        {
            if (promptView != null)
            {
                promptView.Show();
            }
            else if (interactionPrompt != null)
            {
                interactionPrompt.SetActive(true);
            }
        }

        void HidePrompt(bool immediate)
        {
            if (promptView != null)
            {
                promptView.Hide(immediate);
            }
            else if (interactionPrompt != null)
            {
                interactionPrompt.SetActive(false);
            }
        }

        void FindPlayer()
        {
            var pm = FindObjectOfType<PlayerMovement>();
            if (pm != null)
            {
                playerMovement = pm;
                playerTransform = pm.transform;
                return;
            }

            var p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                playerMovement = p.GetComponentInChildren<PlayerMovement>();
                playerTransform = playerMovement != null ? playerMovement.transform : p.transform;
            }
        }

        bool IsPlayer(Collider2D col)
        {
            return col != null && col.GetComponentInParent<PlayerMovement>() != null;
        }

        private KeyCollectionHUD FindKeyHUD()
        {
            if (keyHUD != null) return keyHUD;
            if (KeyCollectionHUD.Instance != null) return KeyCollectionHUD.Instance;

            var all = FindObjectsOfType<KeyCollectionHUD>(true);
            if (all != null && all.Length > 0)
            {
                keyHUD = all[0];
                return keyHUD;
            }

            return null;
        }
    }
}

