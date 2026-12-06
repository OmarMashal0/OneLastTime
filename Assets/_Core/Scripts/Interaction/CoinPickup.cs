using UnityEngine;
using OneLastTime.Player;

namespace OneLastTime.Interaction
{
    // A mon coin: spins through its 8-frame sheet and bobs. When Ryu gets close it is pulled to him,
    // then pops up, shrinks into him and rings (the chime climbs in pitch when coins are grabbed in a row).
    [SelectionBase]
    [RequireComponent(typeof(Collider2D))]
    public sealed class CoinPickup : MonoBehaviour
    {
        [SerializeField, Min(1)] private int value = 1;
        [SerializeField] private Transform artwork;
        [SerializeField] private Texture2D spinSheet;     // 8 frames of 16x16
        [SerializeField] private float framesPerSecond = 8f;
        [SerializeField] private float bobHeight = 0.08f;
        [SerializeField] private float magnetRadius = 0.8f;

        const int FrameSize = 16, FrameCount = 8;
        const float PixelsPerUnit = 20f;
        static Sprite[] frames;

        Vector3 origin, collectStart;
        SpriteRenderer sprite;
        Transform collector, pullTarget;
        Collider2D pullBody;
        string id;
        float phase, collectTime, pull;
        bool picked;

        void Awake()
        {
            if (artwork == null) artwork = transform;
            // Moving the Art child must move the pickup, its home position and its save identity together.
            if (artwork != transform && artwork.parent == transform)
            {
                transform.position = artwork.position;
                artwork.localPosition = Vector3.zero;
            }
            origin = transform.localPosition;
            id = gameObject.scene.path + ":" + transform.position.ToString("F3");
            sprite = artwork.GetComponent<SpriteRenderer>();
            phase = Mathf.Repeat(transform.position.x * 1.7f, FrameCount);   // never negative, so the frame index stays in range
            GetComponent<Collider2D>().isTrigger = true;
            if (frames == null && spinSheet != null && spinSheet.width >= FrameSize * FrameCount)
            {
                frames = new Sprite[FrameCount];
                for (int i = 0; i < FrameCount; i++)
                    frames[i] = Sprite.Create(spinSheet, new Rect(i * FrameSize, 0, FrameSize, FrameSize),
                        new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
        }

        void Start()
        {
            if (PlayerCoins.WasCollected(id)) Destroy(gameObject);
        }

        void Update()
        {
            if (picked) { AnimateCollect(); return; }

            if (sprite != null && frames != null)
                sprite.sprite = frames[(int)(Time.time * framesPerSecond + phase) % FrameCount];

            // drift toward Ryu once he is close, faster the longer it is pulled
            if (pullTarget == null)
            {
                var wallet = FindObjectOfType<PlayerCoins>();
                if (wallet != null) { pullTarget = wallet.transform; pullBody = wallet.GetComponent<Collider2D>(); }
            }
            Vector3 home = transform.parent != null ? transform.parent.TransformPoint(origin) : origin;
            Vector3 target = pullBody != null ? (Vector3)pullBody.bounds.center : pullTarget != null ? pullTarget.position : home;
            bool near = pullTarget != null && Vector2.Distance(home, target) < magnetRadius;
            pull = near ? pull + Time.deltaTime * 3f : Mathf.Max(0f, pull - Time.deltaTime * 4f);
            float bob = Mathf.Sin(Time.time * 3.2f + phase) * bobHeight;
            Vector3 rest = home + Vector3.up * bob;
            transform.position = Vector3.Lerp(rest, target, Mathf.Clamp01(pull * pull));
        }

        void AnimateCollect()
        {
            collectTime += Time.deltaTime;
            float t = Mathf.Clamp01(collectTime / 0.22f);
            Vector3 end = collector != null ? collector.position + Vector3.up * 1.4f : collectStart + Vector3.up;
            Vector3 hop = Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.5f;
            transform.position = Vector3.Lerp(collectStart, end, t) + hop;
            artwork.localScale = Vector3.one * (1f + Mathf.Sin(t * Mathf.PI) * 0.4f) * (1f - t * 0.8f);
            if (sprite != null && frames != null) sprite.sprite = frames[(int)(collectTime * 30f) % FrameCount];
            if (t >= 1f) Destroy(gameObject);
        }

        void OnTriggerEnter2D(Collider2D other) => TryCollect(other);
        void OnTriggerStay2D(Collider2D other) => TryCollect(other);

        private void TryCollect(Collider2D other)
        {
            if (picked || GameInput.Blocked || Time.timeScale <= 0f) return;
            var wallet = other.GetComponentInParent<PlayerCoins>();
            if (wallet == null) return;
            var movement = wallet.GetComponent<PlayerMovement>();
            if (movement == null || !movement.canMove) return;
            picked = true;
            GetComponent<Collider2D>().enabled = false;
            if (!PlayerCoins.Collect(id, value)) { Destroy(gameObject); return; }
            collector = wallet.transform;
            collectStart = transform.position;
            wallet.ShowPickup(value, collectStart);
            OneLastTime.Effects.ActionFeedback.Burst(transform.position, new Color(1f, 0.82f, 0.35f), 6);
            OneLastTime.Effects.ActionFeedback.Ring(transform.position, new Color(1f, 0.9f, 0.55f, 0.9f), 0.5f);
        }
    }
}
