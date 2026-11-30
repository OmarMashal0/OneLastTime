using System.Collections;
using UnityEngine;
using OneLastTime.Player;
using OneLastTime.Systems;
using OneLastTime.UI;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(Collider2D))]
    public class PaintingFrameInspect : MonoBehaviour
    {
        [Header("Interaction")]
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private GameObject interactionPrompt;
        [SerializeField] private InteractionPromptView promptView;
        [SerializeField] private float interactDistance = 2.8f;

        [Header("Dialogue Content")]
        [TextArea(2, 3)]
        [SerializeField] private string inspectDialogue = "This painting looks familiar. Two missing fragments, and a seam behind the frame.";
        [TextArea(2, 3)]
        [SerializeField] private string wrongPieceDialogue = "This fragment belongs to another painting.";
        [TextArea(2, 3)]
        [SerializeField] private string correctPieceDialogue = "That fits. One fragment left.";
        [TextArea(2, 3)]
        [SerializeField] private string clanDiscoveryDialogue = "Wait... That's my crest. It belongs to my clan.";
        [TextArea(2, 3)]
        [SerializeField] private string pocketPieceDialogue = "The missing fragment. I've been carrying it all along.";
        [TextArea(2, 3)]
        [SerializeField] private string completedDialogue = "There. The crest is whole again.";
        [SerializeField] private float dialogueDuration = 3.2f;

        [Header("Camera Settings")]
        [SerializeField] private float zoomedOrthoSize = 3.5f;
        [SerializeField] private float normalOrthoSize = 5.0f;
        [SerializeField] private float zoomDuration = 0.4f;
        [SerializeField] private Vector3 cameraFocusOffset = new Vector3(0f, -1.25f, 0f);

        [Header("Left Piece Assembly")]
        [SerializeField] private Sprite[] leftPieceFrames;
        [SerializeField] private float frameDuration = 0.15f;

        [Header("Right Piece Assembly")]
        [SerializeField] private Sprite[] rightPieceFrames;

        [Header("Secret Drawer")]
        [SerializeField] private PuzzleDrawer secretDrawer;

        [Header("State")]
        [SerializeField] private bool leftPiecePlaced = false;
        [SerializeField] private bool bothPiecesPlaced = false;

        private SpriteRenderer frameRenderer;
        private Vector3 initialLocalScale;
        private float initialSpriteWidth = 1086f;
        private Vector3 initialPromptLocalScale;
        private Vector3 initialPromptLocalPosition;
        private BoxCollider2D frameCollider;
        private Vector2 initialColliderSize;
        private bool playerInRange;
        private bool isInspecting;
        private Transform playerTransform;
        private PlayerMovement playerMovement;

        public bool LeftPiecePlaced => leftPiecePlaced;
        public bool BothPiecesPlaced => bothPiecesPlaced;

        void Awake()
        {
            frameCollider = GetComponent<BoxCollider2D>();
            if (frameCollider != null)
            {
                frameCollider.isTrigger = true;
                initialColliderSize = frameCollider.size;
            }

            frameRenderer = GetComponent<SpriteRenderer>();
            initialLocalScale = transform.localScale;

            if (frameRenderer != null && frameRenderer.sprite != null)
            {
                initialSpriteWidth = frameRenderer.sprite.rect.width;
            }

            if (promptView == null)
            {
                promptView = GetComponentInChildren<InteractionPromptView>(true);
            }

            if (interactionPrompt == null && promptView != null)
            {
                interactionPrompt = promptView.gameObject;
            }

            if (interactionPrompt != null)
            {
                initialPromptLocalScale = interactionPrompt.transform.localScale;
                initialPromptLocalPosition = interactionPrompt.transform.localPosition;
            }

            HidePrompt(true);
        }

        void Start()
        {
            FindPlayer();

            if (bothPiecesPlaced && rightPieceFrames != null && rightPieceFrames.Length > 0)
            {
                SetFrameSprite(rightPieceFrames[rightPieceFrames.Length - 1]);
            }
            else if (leftPiecePlaced && leftPieceFrames != null && leftPieceFrames.Length > 0)
            {
                SetFrameSprite(leftPieceFrames[leftPieceFrames.Length - 1]);
            }
        }

        void Update()
        {
            if (isInspecting) return;

            if (playerTransform == null)
            {
                FindPlayer();
                if (playerTransform == null) return;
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

            if (playerInRange && Input.GetKeyDown(interactKey))
            {
                StartCoroutine(InspectSequence());
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (isInspecting) return;
            if (IsPlayer(other))
            {
                playerInRange = true;
                ShowPrompt();
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (isInspecting) return;
            if (IsPlayer(other))
            {
                playerInRange = false;
                HidePrompt(false);
            }
        }

        IEnumerator InspectSequence()
        {
            isInspecting = true;
            HidePrompt(true);

            if (bothPiecesPlaced)
            {
                yield return StartCoroutine(RunDialogueRoutine(completedDialogue));
                isInspecting = false;
                yield break;
            }

            PuzzlePieceType heldPiece = PuzzleInventoryHUD.HeldPiece;

            if (leftPiecePlaced)
            {
                yield return StartCoroutine(RunDialogueRoutine("One fragment still missing."));
                isInspecting = false;
                yield break;
            }

            if (heldPiece == PuzzlePieceType.CherryBlossom)
            {
                // place the correct piece and proceed into the dramatic revelation
                yield return StartCoroutine(PlaceCorrectPieceSequence());
            }
            else if (heldPiece == PuzzlePieceType.JapaneseWave)
            {
                // wrong piece
                yield return StartCoroutine(RunDialogueRoutine(wrongPieceDialogue));
            }
            else
            {
                // discover hud on first inspect
                var hud = PuzzleInventoryHUD.Instance;
                if (hud != null)
                {
                    hud.Discover();
                }

                // no piece held, inspect empty frame
                yield return StartCoroutine(RunDialogueRoutine(inspectDialogue));
            }

            isInspecting = false;
        }

        IEnumerator PlaceCorrectPieceSequence()
        {
            FreezePlayer(true);

            // stage player slightly to the left so painting is clearly visible
            yield return StartCoroutine(StagePlayerBesideFrame(0.2f));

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
            }

            yield return new WaitForSeconds(zoomDuration * 0.5f);

            // play left piece frames animation while matching scale
            if (leftPieceFrames != null && leftPieceFrames.Length > 0)
            {
                for (int i = 0; i < leftPieceFrames.Length; i++)
                {
                    if (leftPieceFrames[i] != null)
                    {
                        SetFrameSprite(leftPieceFrames[i]);
                    }
                    yield return new WaitForSeconds(frameDuration);
                }
            }

            leftPiecePlaced = true;

            // hide inventory hud completely after placing the piece
            var hud = PuzzleInventoryHUD.Instance;
            if (hud != null)
            {
                hud.HideHUD();
            }

            if (overlay != null)
            {
                overlay.ShowDirectSubtitle(correctPieceDialogue);
            }

            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration + 0.4f, interactKey);

            if (overlay != null)
            {
                yield return overlay.FadeOutSubtitle(0.2f);
                StartCoroutine(overlay.FadeVignette(0f, 0.2f));
            }
            if (camFollow != null)
            {
                camFollow.ClearFocus();
                StartCoroutine(camFollow.ZoomTo(normalOrthoSize, zoomDuration));
            }

            FreezePlayer(false);
            yield return new WaitForSeconds(1.1f);
            FreezePlayer(true);

            float returnTime = Mathf.Clamp(Mathf.Abs(playerTransform.position.x -
                (transform.position.x - 1.6f)) / 5f, 0.3f, 1f);
            yield return StagePlayerBesideFrame(returnTime);
            if (camFollow != null)
            {
                camFollow.FocusOnTarget(transform, cameraFocusOffset, 0.4f);
                StartCoroutine(camFollow.ZoomTo(zoomedOrthoSize, zoomDuration));
            }
            if (overlay != null) StartCoroutine(overlay.FadeVignette(0.6f, 0.3f));
            yield return new WaitForSeconds(0.35f);
            yield return PlaceSecondPocketPieceSequence(camFollow, overlay);
        }

        IEnumerator PlaceSecondPocketPieceSequence(CameraFollow camFollow, ConfrontationOverlay overlay)
        {
            // first realization dialogue
            if (overlay != null)
            {
                overlay.ShowDirectSubtitle(clanDiscoveryDialogue);
            }
            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration + 0.4f, interactKey);

            // second dialogue: taking the piece from pocket
            if (overlay != null)
            {
                overlay.ShowDirectSubtitle(pocketPieceDialogue);
            }
            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration * 0.85f + 0.4f, interactKey);

            // fade out subtitle before placing piece
            if (overlay != null)
            {
                yield return overlay.FadeOutSubtitle(0.2f);
            }

            // play right piece frames animation (second piece putting in place)
            if (rightPieceFrames != null && rightPieceFrames.Length > 0)
            {
                for (int i = 0; i < rightPieceFrames.Length; i++)
                {
                    if (rightPieceFrames[i] != null)
                    {
                        SetFrameSprite(rightPieceFrames[i]);
                    }
                    yield return new WaitForSeconds(frameDuration);
                }
            }

            bothPiecesPlaced = true;

            // show completed dialogue
            if (overlay != null)
            {
                overlay.ShowDirectSubtitle(completedDialogue);
            }
            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration + 0.4f, interactKey);

            // fade out subtitle and remove gray vignette before drawer opening animation
            if (overlay != null)
            {
                StartCoroutine(overlay.FadeVignette(0f, 0.3f));
                yield return overlay.FadeOutSubtitle(0.3f);
            }

            // trigger secret drawer opening (no text and no gray vignette during opening animation)
            if (secretDrawer == null)
            {
                secretDrawer = FindObjectOfType<PuzzleDrawer>();
            }

            if (secretDrawer != null)
            {
                if (camFollow != null) camFollow.FocusOnTarget(secretDrawer.transform, Vector3.up * 0.7f);
                yield return StartCoroutine(secretDrawer.OpenDrawerSequence(camFollow));
            }

            if (secretDrawer != null) secretDrawer.SetOpenEmptySprite();
            FreezePlayer(false);
            if (camFollow != null)
            {
                camFollow.ClearFocus();
                StartCoroutine(camFollow.ZoomTo(normalOrthoSize, zoomDuration));
            }
        }

        IEnumerator RunDialogueRoutine(string text)
        {
            FreezePlayer(true);

            yield return StartCoroutine(StagePlayerBesideFrame(0.2f));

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
                overlay.ShowDirectSubtitle(text);
            }

            yield return ConfrontationOverlay.WaitForAdvance(dialogueDuration + 0.4f, interactKey);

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

        void SetFrameSprite(Sprite s)
        {
            if (frameRenderer == null || s == null) return;
            frameRenderer.sprite = s;

            // maintain exact world dimensions
            if (s.rect.width > 0 && initialSpriteWidth > 0)
            {
                float scaleMultiplier = initialSpriteWidth / s.rect.width;
                transform.localScale = new Vector3(
                    initialLocalScale.x * scaleMultiplier,
                    initialLocalScale.y * scaleMultiplier,
                    initialLocalScale.z
                );

                // keep interaction prompt at original world size and position
                if (interactionPrompt != null)
                {
                    interactionPrompt.transform.localScale = new Vector3(
                        initialPromptLocalScale.x / scaleMultiplier,
                        initialPromptLocalScale.y / scaleMultiplier,
                        initialPromptLocalScale.z
                    );
                    interactionPrompt.transform.localPosition = new Vector3(
                        initialPromptLocalPosition.x,
                        initialPromptLocalPosition.y / scaleMultiplier,
                        initialPromptLocalPosition.z
                    );
                }

                // maintain exact world collider bounds
                if (frameCollider != null && initialColliderSize != Vector2.zero)
                {
                    frameCollider.size = initialColliderSize / scaleMultiplier;
                }
            }
        }

        IEnumerator StagePlayerBesideFrame(float duration)
        {
            if (playerTransform == null) yield break;

            float targetX = transform.position.x - 1.6f;
            float startX = playerTransform.position.x;
            float y = playerTransform.position.y;
            float z = playerTransform.position.z;

            var animator = playerTransform.GetComponentInChildren<Animator>();
            bool movementEnabled = playerMovement != null && playerMovement.enabled;
            if (playerMovement != null) playerMovement.enabled = false;
            try
            {
                Vector3 facing = playerTransform.localScale;
                facing.x = Mathf.Abs(facing.x) * (targetX < startX ? -1f : 1f);
                playerTransform.localScale = facing;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float curX = Mathf.Lerp(startX, targetX, elapsed / duration);
                    playerTransform.position = new Vector3(curX, y, z);
                    if (animator != null) animator.SetFloat("moveSpeed", Mathf.Abs(targetX - startX) / duration);
                    yield return null;
                }
                playerTransform.position = new Vector3(targetX, y, z);
            }
            finally
            {
                if (animator != null) animator.SetFloat("moveSpeed", 0f);
                if (playerMovement != null) playerMovement.enabled = movementEnabled;
            }

            // face right towards the frame
            Vector3 ls = playerTransform.localScale;
            ls.x = Mathf.Abs(ls.x);
            playerTransform.localScale = ls;
        }

        void FreezePlayer(bool freeze)
        {
            if (playerMovement == null) FindPlayer();

            if (playerMovement != null)
            {
                playerMovement.canMove = !freeze;
            }

            if (freeze && playerTransform != null)
            {
                var rb = playerTransform.GetComponentInParent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.velocity = Vector2.zero;
                }

                var anim = playerTransform.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    anim.SetFloat("moveSpeed", 0f);
                    anim.SetBool("isWalking", false);
                }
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
            playerMovement = FindObjectOfType<PlayerMovement>();
            if (playerMovement != null)
            {
                playerTransform = playerMovement.transform;
            }
            else
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    playerTransform = player.transform;
                    playerMovement = player.GetComponent<PlayerMovement>();
                }
            }
        }

        bool IsPlayer(Collider2D other)
        {
            if (other.CompareTag("Player")) return true;
            if (playerTransform != null && (other.transform == playerTransform || other.transform.IsChildOf(playerTransform))) return true;
            return false;
        }
    }
}
