using UnityEngine;

namespace Level5Hideout.Enemies
{
    public sealed class YamiShurikenReaction : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float duration = 0.36f;
        private SpriteRenderer body, pose;
        private float elapsed, scale;
        private bool playing, restoreBody;
        private bool heavyReaction;
        private float reactionDuration, recoilDirection;
        public void Play()
        {
            BeginReaction(false, 0);
        }
        public void PlayHeavy(float direction)
        {
            BeginReaction(true, direction);
            if (playing) OneLastTime.Effects.ActionFeedback.HitFlash(pose, .045f);
        }
        private void BeginReaction(bool heavy, float direction)
        {
            if (frames == null || frames.Length == 0) return;
            if (body == null) body = GetComponent<SpriteRenderer>();
            if (pose == null)
            {
                pose = new GameObject("Shuriken Recoil").AddComponent<SpriteRenderer>();
                pose.transform.SetParent(transform, false);
                var collider = GetComponent<Collider2D>();
                float height = 0;
                foreach (var frame in frames) height = Mathf.Max(height, frame.bounds.size.y);
                scale = collider.bounds.size.y / Mathf.Abs(transform.lossyScale.y) / Mathf.Max(0.01f, height);
            }
            if (!playing) restoreBody = body.enabled;
            playing = true;
            heavyReaction = heavy;
            recoilDirection = direction;
            reactionDuration = heavy ? .5f : duration;
            elapsed = 0;
            pose.enabled = true;
            body.enabled = false;
            Draw();
        }
        private void LateUpdate()
        {
            if (!playing) return;
            var boss = GetComponent<Yami>();
            if (boss != null && boss.IsDead) { Restore(); return; }
            elapsed += OneLastTime.UI.GameMenu.GameplayDeltaTime;
            if (elapsed >= reactionDuration) { Restore(); return; }
            Draw();
        }
        private void Draw()
        {
            pose.sprite = frames[Mathf.Min(frames.Length - 1, (int)(elapsed / reactionDuration * frames.Length))];
            pose.sharedMaterial = body.sharedMaterial;
            pose.sortingLayerID = body.sortingLayerID;
            pose.sortingOrder = body.sortingOrder + 1;
            pose.color = body.color;
            pose.flipX = body.flipX;
            pose.flipY = body.flipY;
            pose.transform.localScale = Vector3.one * scale;
            var collider = GetComponent<Collider2D>();
            pose.transform.position = new Vector3(collider.bounds.center.x, collider.bounds.min.y, transform.position.z);
            float recoil = heavyReaction ? Mathf.Sin(Mathf.Clamp01(elapsed / reactionDuration) * Mathf.PI) : 0;
            pose.transform.position += Vector3.right * recoilDirection * .25f * recoil;
            pose.transform.rotation = Quaternion.Euler(0, 0, -recoilDirection * 12f * recoil);
        }
        private void Restore()
        {
            if (playing && body != null) body.enabled = restoreBody;
            playing = false;
            if (pose != null) pose.enabled = false;
        }
        private void OnDisable() => Restore();
    }
}
