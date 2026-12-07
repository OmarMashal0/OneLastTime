using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using OneLastTime.Player;
using OneLastTime.Systems;
using OneLastTime.UI;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(Collider2D))]
    public class DoorTeleport : MonoBehaviour
    {
        [Header("Teleport Target")]
        [SerializeField] private Transform destination;
        [SerializeField] private string destinationScene;
        [SerializeField] private string destinationEntry;
        private static string pendingScene, pendingEntry;
        private bool waitForInteractRelease;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEntry()
        {
            SceneManager.sceneLoaded -= PlaceAtEntry;
            pendingScene = pendingEntry = null;
        }

        private static void PlaceAtEntry(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != pendingScene) return;
            SceneManager.sceneLoaded -= PlaceAtEntry;
            var marker = GameObject.Find(pendingEntry);
            pendingScene = pendingEntry = null;
            var player = FindObjectOfType<PlayerMovement>();
            if (marker == null || player == null)
            {
                Debug.LogError("Door arrival marker or player is missing in " + scene.name);
                return;
            }
            player.transform.position = marker.transform.position;
            var scale = player.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * Mathf.Sign(marker.transform.lossyScale.x);
            player.transform.localScale = scale;
            var body = player.GetComponent<Rigidbody2D>();
            if (body != null) { body.position = marker.transform.position; body.velocity = Vector2.zero; }
            Physics2D.SyncTransforms();
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.SetEntryPosition(marker.transform.position);
            var pet = FindObjectOfType<OneLastTime.Pet.PetFollower>();
            if (pet != null) pet.SnapToPlayer();
            var camera = FindObjectOfType<CameraFollow>();
            if (camera != null) camera.SnapToTarget();
            foreach (var door in FindObjectsOfType<DoorTeleport>()) door.waitForInteractRelease = true;
        }

        [Header("Interaction")]
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private GameObject interactionPrompt;

        [Header("Player Scaling")]
        [SerializeField] private float targetPlayerScale = 2f;

        [Header("Camera Transition")]
        [SerializeField] private bool updateCameraLimits = true;
        [SerializeField] private float newMinX = -2.5f;
        [SerializeField] private float newMaxX = 20.0f;
        [SerializeField] private float newMinY = -20.0f;
        [SerializeField] private float newMaxY = -18.0f;

        [Header("Fade Timings")]
        [SerializeField] private float fadeDuration = 0.4f;
        [SerializeField] private float blackoutHoldTime = 0.15f;

        [Header("Door Open Animation")]
        [SerializeField] private SpriteRenderer doorSpriteRenderer;
        [SerializeField] private Sprite[] openFrames;
        [SerializeField] private float openFrameRate = 12f;

        private bool isPlayerInZone;
        private GameObject playerObj;
        private PlayerMovement playerMovement;
        private bool isTransitioning;

        public Transform Destination { get => destination; set => destination = value; }
        public GameObject InteractionPrompt { get => interactionPrompt; set => interactionPrompt = value; }
        public bool IsTransitioning => isTransitioning;

        private InteractableTarget interactableTarget;

        void Awake()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;

            if (doorSpriteRenderer == null)
                doorSpriteRenderer = GetComponent<SpriteRenderer>();

            if (openFrames != null && openFrames.Length > 0 && doorSpriteRenderer != null)
                doorSpriteRenderer.sprite = openFrames[0];

            if (interactionPrompt != null)
                interactionPrompt.SetActive(false);

            interactableTarget = GetComponent<InteractableTarget>();
            if (interactableTarget != null)
            {
                interactableTarget.canInteractCheck = () => !isTransitioning && !waitForInteractRelease;
            }
        }

        public void StartDoorTransition()
        {
            if (isTransitioning) return;
            if (playerObj == null)
            {
                var pm = FindObjectOfType<PlayerMovement>();
                if (pm != null)
                {
                    playerMovement = pm;
                    playerObj = pm.gameObject;
                }
                else
                {
                    var p = GameObject.FindWithTag("Player");
                    if (p != null)
                    {
                        playerMovement = p.GetComponentInChildren<PlayerMovement>();
                        playerObj = playerMovement != null ? playerMovement.gameObject : p;
                    }
                }
            }
            StartCoroutine(TransitionRoutine());
        }

        void Update()
        {
            if (waitForInteractRelease)
            {
                waitForInteractRelease = OneLastTime.GameInput.Held(OneLastTime.GameInput.Action.Interact);
                return;
            }
            // if handled by interactable target, do not double-check key
            if (interactableTarget != null) return;

            if (!isPlayerInZone || isTransitioning) return;

            if (OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Interact))
            {
                StartDoorTransition();
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (IsPlayer(other))
            {
                isPlayerInZone = true;
                playerMovement = other.GetComponentInParent<PlayerMovement>();
                playerObj = playerMovement != null ? playerMovement.gameObject : other.gameObject;

                if (interactableTarget == null && interactionPrompt != null && !isTransitioning)
                {
                    interactionPrompt.SetActive(true);
                }
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (IsPlayer(other))
            {
                isPlayerInZone = false;
                if (interactableTarget == null && interactionPrompt != null)
                {
                    interactionPrompt.SetActive(false);
                }
            }
        }

        IEnumerator TransitionRoutine()
        {
            bool changesScene = !string.IsNullOrWhiteSpace(destinationScene);
            if (playerObj == null || (!changesScene && destination == null)) yield break;
            if (changesScene && !Application.CanStreamedLevelBeLoaded(destinationScene))
            {
                Debug.LogError($"Door destination '{destinationScene}' is missing from Build Settings.", this);
                yield break;
            }
            var health = playerObj.GetComponent<PlayerHealth>();
            if (health != null && health.IsDead) yield break;

            isTransitioning = true;
            if (interactionPrompt != null) interactionPrompt.SetActive(false);

            // freeze player movement
            if (playerMovement != null) playerMovement.canMove = false;
            // walking through a door is not a cutscene, so keep the cinema bars away
            var overlay = ConfrontationOverlay.Instance;
            if (overlay != null) overlay.SuppressMovementLockLetterbox = true;
            var rb = playerObj.GetComponentInParent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;

            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.DoorOpen);
            // play door opening animation frames
            if (doorSpriteRenderer == null)
                doorSpriteRenderer = GetComponent<SpriteRenderer>();

            if (openFrames != null && openFrames.Length > 0 && doorSpriteRenderer != null)
            {
                float delayPerFrame = 1f / Mathf.Max(1f, openFrameRate);
                for (int i = 0; i < openFrames.Length; i++)
                {
                    if (openFrames[i] != null)
                        doorSpriteRenderer.sprite = openFrames[i];
                    yield return new WaitForSeconds(delayPerFrame);
                }
            }

            // fade to black
            var fader = ScreenFader.Instance;
            if (fader != null)
            {
                yield return fader.FadeToBlack(fadeDuration);
            }
            else
            {
                yield return new WaitForSeconds(fadeDuration);
            }

            // reset door back to closed frame during blackout
            if (openFrames != null && openFrames.Length > 0 && doorSpriteRenderer != null)
            {
                doorSpriteRenderer.sprite = openFrames[0];
            }

            if (changesScene)
            {
                if (health != null && health.IsDead)
                {
                    // The checkpoint manager owns the fade and control restore after a fatal hit.
                    if (overlay != null) overlay.SuppressMovementLockLetterbox = false;
                    isTransitioning = false;
                    yield break;
                }
                ScreenFader.PrepareArrival(destinationScene, fadeDuration, blackoutHoldTime);
                if (!string.IsNullOrWhiteSpace(destinationEntry))
                {
                    pendingScene = destinationScene;
                    pendingEntry = destinationEntry;
                    SceneManager.sceneLoaded -= PlaceAtEntry;
                    SceneManager.sceneLoaded += PlaceAtEntry;
                }
                SceneManager.LoadSceneAsync(destinationScene, LoadSceneMode.Single);
                yield break;
            }

            // teleport and scale player
            if (targetPlayerScale > 0f)
            {
                float facingSign = Mathf.Sign(playerObj.transform.localScale.x);
                if (facingSign == 0f) facingSign = 1f;
                playerObj.transform.localScale = new Vector3(targetPlayerScale * facingSign, targetPlayerScale, targetPlayerScale);
            }

            playerObj.transform.position = destination.position;

            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = destination.position;
            }

            // update camera boundaries
            var cam = Camera.main;
            if (cam != null)
            {
                var cf = cam.GetComponent<CameraFollow>();
                if (cf != null)
                {
                    if (updateCameraLimits)
                    {
                        float finalMaxX = newMaxX;
                        if (destination.position.y > -35f && destination.position.y < -15f)
                        {
                            var rightWall = GameObject.Find("RightWall");
                            if (rightWall != null)
                            {
                                float halfWidth = (cam != null && cam.orthographic) ? cam.orthographicSize * cam.aspect : 8.89f;
                                float calculatedMaxX = rightWall.transform.position.x - halfWidth;
                                if (calculatedMaxX > finalMaxX)
                                {
                                    finalMaxX = calculatedMaxX;
                                }
                            }
                        }

                        cf.SetLimits(newMinX, finalMaxX, newMinY, newMaxY);
                    }
                    cf.SnapToTarget();
                }
            }

            // hold blackout briefly
            if (blackoutHoldTime > 0f)
            {
                yield return new WaitForSeconds(blackoutHoldTime);
            }

            // fade back in
            if (fader != null)
            {
                yield return fader.FadeFromBlack(fadeDuration);
            }

            // restore player movement
            if (playerMovement != null) playerMovement.canMove = true;
            if (overlay != null) overlay.SuppressMovementLockLetterbox = false;
            isTransitioning = false;
        }

        bool IsPlayer(Collider2D other)
        {
            return other.CompareTag("Player") || other.GetComponentInParent<PlayerMovement>() != null;
        }
    }
}
