using System.Collections;
using OneLastTime.Systems;
using UnityEngine;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class JailGateButton : MonoBehaviour
    {
        [SerializeField] private Transform jailPanel;
        [SerializeField] private InteractionPromptView prompt;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private float liftHeight = 5.5f;
        [SerializeField] private float liftDuration = 1.1f;
        [SerializeField] private float horizontalRange = 0.9f;
        [SerializeField] private float verticalRange = 2f;

        private PlayerMovement player;
        private bool promptVisible;
        private bool pressed;

        private void Awake()
        {
            if (prompt != null) prompt.Hide(true);
        }

        private void Update()
        {
            if (pressed || jailPanel == null) return;

            if (player == null) player = FindObjectOfType<PlayerMovement>();
            if (player == null) return;

            Vector3 offset = player.transform.position - transform.position;
            bool nearby = player.canMove
                && Mathf.Abs(offset.x) <= horizontalRange
                && Mathf.Abs(offset.y) <= verticalRange;

            if (nearby != promptVisible)
            {
                promptVisible = nearby;
                if (prompt != null)
                {
                    if (nearby) prompt.Show();
                    else prompt.Hide();
                }
            }

            if (nearby && OneLastTime.GameInput.Down(OneLastTime.GameInput.Action.Interact)) StartCoroutine(RaisePanel());
        }

        private IEnumerator RaisePanel()
        {
            pressed = true;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.ButtonPress);
            if (prompt != null) prompt.Hide(true);
            if (pressedSprite != null) GetComponent<SpriteRenderer>().sprite = pressedSprite;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.BarsRaise);

            Vector3 start = jailPanel.position;
            Vector3 end = start + Vector3.up * liftHeight;
            var mainCamera = Camera.main;
            var cameraFollow = mainCamera != null ? mainCamera.GetComponent<CameraFollow>() : null;
            const float focusDuration = 0.45f;
            if (cameraFollow != null)
            {
                // Keep the base of the gate and the opening in view as the bars rise.
                Vector3 frameCenter = start - Vector3.up * 0.10f;
                cameraFollow.FocusOnTarget(transform, frameCenter - transform.position, focusDuration);
            }

            try
            {
                if (cameraFollow != null) yield return new WaitForSeconds(focusDuration);

                float elapsed = 0f;
                while (elapsed < liftDuration)
                {
                    elapsed += Time.deltaTime;
                    float progress = Mathf.SmoothStep(0f, 1f, elapsed / liftDuration);
                    jailPanel.position = Vector3.Lerp(start, end, progress);
                    yield return null;
                }

                jailPanel.position = end;
                if (cameraFollow != null && cameraFollow.Target == transform) yield return new WaitForSeconds(0.28f);
            }
            finally
            {
                if (cameraFollow != null && cameraFollow.Target == transform) cameraFollow.ClearFocus();
            }
        }
    }
}
