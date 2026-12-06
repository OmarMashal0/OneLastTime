using System.Collections;
using OneLastTime.Combat;
using UnityEngine;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
    public sealed class BreakableMuseumExit : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1)] private int hitsRequired = 3;
        private int hits;
        private Coroutine shake;
        private Vector3 restPosition;
        public bool IsDead { get; private set; }

        private void Awake() => restPosition = transform.localPosition;

        public void TakeDamage(int damage)
        {
            if (IsDead || damage <= 0) return;
            if (shake != null) StopCoroutine(shake);
            transform.localPosition = restPosition;
            if (++hits < hitsRequired)
            {
                OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.WallHit);
                shake = StartCoroutine(Shake());
                return;
            }
            IsDead = true;
            OneLastTime.PlayerProgression.AwardXP(50, "museum.escape");
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.WallBreak);
            StartCoroutine(BreakWall());
        }

        private IEnumerator Shake()
        {
            for (float t = 0; t < 0.2f; t += Time.deltaTime)
            {
                transform.localPosition = restPosition + Vector3.right *
                    (Mathf.Sin(t * 95f) * 0.035f * hits * (1f - t / 0.2f));
                yield return null;
            }
            transform.localPosition = restPosition;
            shake = null;
        }

        private IEnumerator BreakWall()
        {
            var wall = GetComponent<SpriteRenderer>();
            var collider = GetComponent<BoxCollider2D>();
            collider.enabled = false;
            var source = wall.sprite;
            const int columns = 3, rows = 6;
            const float duration = 0.85f;
            var pieces = new SpriteRenderer[columns * rows];
            var origins = new Vector3[pieces.Length];
            var velocities = new Vector3[pieces.Length];
            var sprites = new Sprite[pieces.Length];
            // Crop only the solid wall, leaving the baked light outside the fragments.
            Vector2 size = collider.size;
            Vector2 low = collider.offset - size * 0.5f;
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int i = y * columns + x;
                Vector2 local = low + new Vector2(x * size.x / columns, y * size.y / rows);
                Vector2 pixel = source.rect.position + source.pivot + local * source.pixelsPerUnit;
                var rect = new Rect(pixel.x, pixel.y, size.x * source.pixelsPerUnit / columns,
                    size.y * source.pixelsPerUnit / rows);
                sprites[i] = Sprite.Create(source.texture, rect, Vector2.one * 0.5f,
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                var piece = new GameObject("WallPiece").AddComponent<SpriteRenderer>();
                piece.transform.SetParent(transform, false);
                piece.transform.localPosition = local + new Vector2(size.x / columns, size.y / rows) * 0.5f;
                piece.sprite = sprites[i];
                piece.sortingLayerID = wall.sortingLayerID;
                piece.sortingOrder = wall.sortingOrder + 1;
                piece.color = wall.color;
                pieces[i] = piece;
                origins[i] = piece.transform.position;
                velocities[i] = new Vector3(Random.Range(1.2f, 4f), Random.Range(0.5f, 3f));
            }
            wall.enabled = false;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    pieces[i].transform.position = origins[i] + velocities[i] * t + Vector3.down * (8f * t * t);
                    pieces[i].transform.rotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 1 : -1) * t * 100f);
                    var color = wall.color;
                    color.a *= 1f - Mathf.InverseLerp(0.5f, duration, t);
                    pieces[i].color = color;
                }
                yield return null;
            }
            foreach (var sprite in sprites) Destroy(sprite);
            Destroy(gameObject);
        }
    }
}
