using System.Collections;
using UnityEngine;

namespace OneLastTime.Interaction
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class FallingDisplay : MonoBehaviour
    {
        [SerializeField] private Sprite fragment;
        // ryu falls at ~41 u/s^2 (gravity 9.81 x scale 3 + fall multiplier boost); keep the pot clearly slower
        [SerializeField] private float fallAcceleration = 24f;
        private bool falling;

        public void Drop(Transform support)
        {
            if (falling) return;
            falling = true;
            StartCoroutine(FallAndBreak(support));
        }

        private IEnumerator FallAndBreak(Transform support)
        {
            var artwork = GetComponent<SpriteRenderer>();
            var platform = support != null ? support.GetComponent<Collider2D>() : null;
            while (platform != null && platform.bounds.min.x < artwork.bounds.center.x &&
                platform.bounds.max.x > artwork.bounds.center.x)
                yield return null;

            float landingY = artwork.bounds.min.y - 6f;
            var hits = Physics2D.RaycastAll(artwork.bounds.center, Vector2.down, 20f, 1 << 6);
            foreach (var hit in hits)
            {
                if (hit.collider.isTrigger || hit.transform == support || hit.transform.IsChildOf(transform)) continue;
                if (hit.point.y >= artwork.bounds.min.y) continue;
                landingY = hit.point.y;
                break;
            }

            float speed = 0f;
            while (artwork.bounds.min.y > landingY)
            {
                speed += fallAcceleration * Time.deltaTime;
                transform.position += Vector3.down * speed * Time.deltaTime;
                transform.Rotate(0f, 0f, 28f * Time.deltaTime);
                yield return null;
            }
            transform.position += Vector3.up * (landingY - artwork.bounds.min.y);
            Vector3 impact = artwork.bounds.center;
            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.PotteryShatter);
            artwork.enabled = false;
            foreach (var collider in GetComponents<Collider2D>()) collider.enabled = false;
            if (fragment != null) yield return Shatter(artwork, impact);
            Destroy(gameObject);
        }

        private IEnumerator Shatter(SpriteRenderer artwork, Vector3 impact)
        {
            var pieces = new SpriteRenderer[10];
            var velocities = new Vector3[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i] = new GameObject("PotShard").AddComponent<SpriteRenderer>();
                pieces[i].transform.SetParent(transform, true);
                pieces[i].sprite = fragment;
                pieces[i].sortingLayerID = artwork.sortingLayerID;
                pieces[i].sortingOrder = artwork.sortingOrder + 1;
                pieces[i].transform.localScale = Vector3.one * Random.Range(0.8f, 1.5f);
                velocities[i] = new Vector3(Random.Range(-3f, 3f), Random.Range(1.5f, 4f));
            }

            for (float time = 0f; time < 0.65f; time += Time.deltaTime)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    pieces[i].transform.position = impact + velocities[i] * time + Vector3.down * (9f * time * time);
                    pieces[i].transform.rotation = Quaternion.Euler(0f, 0f, velocities[i].x * time * 100f);
                    pieces[i].color = new Color(1f, 1f, 1f, 1f - time / 0.65f);
                }
                yield return null;
            }
            foreach (var piece in pieces) Destroy(piece.gameObject);
        }
    }
}
