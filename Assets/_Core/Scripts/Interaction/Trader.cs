using UnityEngine;
using OneLastTime.UI;

namespace OneLastTime.Interaction
{
    // The travelling broker. Plays his idle loop (breathing, a glint off the coin he holds), turns to face
    // Ryu when he comes near, and does a little bow when a deal goes through. Press Interact to open the
    // training scroll with his trade row.
    [RequireComponent(typeof(InteractableTarget))]
    public sealed class Trader : MonoBehaviour
    {
        [SerializeField, Min(1)] private int coinPrice = 5;
        [SerializeField, Min(1)] private int medicinePrice = 3;
        [SerializeField] private Transform artwork;
        [SerializeField] private GameObject promptPrefab;
        [SerializeField] private Sprite[] idleFrames;      // Six imported, foot-anchored cloak poses.
        [SerializeField] private float framesPerSecond = 4f;

        Vector3 PromptOffset => new Vector3(0f, 3.3f * Mathf.Abs(transform.lossyScale.y), 0f);

        InteractableTarget target;
        ProgressionMenu player;
        SpriteRenderer sprite;
        Sprite[] frames;
        Vector3 baseScale;
        float deal;

        public int CoinPrice => Mathf.Max(1, coinPrice);
        public int MedicinePrice => Mathf.Max(1, medicinePrice);
        public bool IsNear(Vector3 at) => Mathf.Abs(at.x - transform.position.x) <= 2.4f && Mathf.Abs(at.y - transform.position.y) <= 3f;

        void Awake()
        {
            target = GetComponent<InteractableTarget>();
            target.EntryRangeX = 1.9f;
            target.ExitRangeX = 2.4f;
            target.EntryRangeY = 2.6f;
            target.ExitRangeY = 3f;
            target.PromptOffset = PromptOffset;
            if (artwork == null) artwork = transform;
            sprite = artwork.GetComponent<SpriteRenderer>();
            baseScale = artwork.localScale;
            frames = idleFrames;
            if (promptPrefab != null)
            {
                var instance = Instantiate(promptPrefab, transform);
                instance.transform.localScale = new Vector3(0.125f, 0.125f, 1f);
                // the prompt sits on Default, which is under the backdrop in some scenes; lift it to the top layer
                var layers = SortingLayer.layers;
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true)) { r.sortingLayerID = layers[layers.Length - 1].id; r.sortingOrder = 200; }
                var prompt = instance.GetComponentInChildren<InteractionPromptView>(true);
                if (prompt != null) { target.PromptView = prompt; prompt.Hide(true); }
            }
            target.OnInteract.AddListener(Interact);
            target.canInteractCheck = CanInteract;
        }

        void Start()
        {
            target.PromptOffset = PromptOffset;
            player = FindObjectOfType<ProgressionMenu>();
            // always stand behind Ryu, never draw over him
            var ryu = player != null ? player.GetComponentInChildren<SpriteRenderer>() : null;
            if (ryu != null)
                foreach (var r in artwork.GetComponentsInChildren<SpriteRenderer>(true))
                    if (r.transform.GetComponentInParent<InteractionPromptView>() == null) { r.sortingLayerID = ryu.sortingLayerID; r.sortingOrder = ryu.sortingOrder - 1; }
            // a touch toward the camera so he wins ties with props on the same order (Ryu stays in front by order)
            if (ryu != null) { var p = artwork.position; artwork.position = new Vector3(p.x, p.y, -0.05f); }
        }

        bool CanInteract()
        {
            if (player == null) player = FindObjectOfType<ProgressionMenu>();
            return player != null && player.CanOpen && IsNear(player.transform.position);
        }

        void Interact()
        {
            if (player == null) player = FindObjectOfType<ProgressionMenu>();
            if (player != null && IsNear(player.transform.position)) player.Open(this);
        }

        public void PlayDeal() { deal = 0.45f; }

        void Update()
        {
            if (OneLastTime.UI.GameMenu.IsPaused) return;
            if (sprite != null && frames != null && frames.Length > 0) sprite.sprite = frames[(int)(Time.time * framesPerSecond) % frames.Length];

            // his art faces left; turn toward Ryu when he is around
            if (player == null) player = FindObjectOfType<ProgressionMenu>();
            if (sprite != null && player != null && Mathf.Abs(player.transform.position.x - transform.position.x) < 6f)
                sprite.flipX = player.transform.position.x > transform.position.x;

            // a quick bow (squash and a nod) when coins change hands; uses unscaled time so it plays under the menu
            deal = Mathf.Max(0f, deal - Time.unscaledDeltaTime);
            float k = deal > 0f ? Mathf.Sin((1f - deal / 0.45f) * Mathf.PI) : 0f;
            artwork.localScale = new Vector3(baseScale.x * (1f + k * 0.05f), baseScale.y * (1f - k * 0.07f), baseScale.z);
        }

        void OnDestroy()
        {
            if (target != null) target.OnInteract.RemoveListener(Interact);
        }
    }
}
