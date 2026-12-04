using System.Collections;
using UnityEngine;

namespace OneLastTime.Effects
{
    public enum SurfaceType { Wood, Stone, Metal }

    public class SurfaceFeedback : MonoBehaviour
    {
        [SerializeField] private SurfaceType surface;
        private static Sprite pixel;

        public void PlayImpact(Vector3 position, float direction)
        {
            var burst = new GameObject(surface + "Impact").AddComponent<SurfaceFeedback>();
            burst.surface = surface;
            burst.transform.position = position;
            burst.StartCoroutine(burst.AnimateImpact(direction));
        }

        private IEnumerator AnimateImpact(float direction)
        {
            if (pixel == null)
                pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.one * 0.5f, 1f);
            var pieces = new SpriteRenderer[7];
            var velocities = new Vector3[pieces.Length];
            Color tint = surface == SurfaceType.Metal ? new Color(1f, 0.85f, 0.35f)
                : surface == SurfaceType.Wood ? new Color(0.65f, 0.39f, 0.22f)
                : new Color(0.85f, 0.8f, 0.7f);
            Vector3 size = surface == SurfaceType.Metal ? new Vector3(0.15f, 0.018f, 1f)
                : surface == SurfaceType.Wood ? new Vector3(0.09f, 0.035f, 1f)
                : new Vector3(0.08f, 0.08f, 1f);
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = new GameObject("Fragment").AddComponent<SpriteRenderer>();
                piece.transform.SetParent(transform, false);
                piece.sprite = pixel;
                piece.sortingLayerName = "ground";
                piece.sortingOrder = 35;
                piece.transform.localScale = size * Random.Range(0.65f, 1.2f);
                velocities[i] = new Vector3(-direction * Random.Range(0.3f, 1.7f), Random.Range(0.3f, 2f));
                if (surface == SurfaceType.Stone) velocities[i] *= 0.45f;
                pieces[i] = piece;
            }
            for (float time = 0f; time < 0.3f; time += Time.deltaTime)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    pieces[i].transform.localPosition = velocities[i] * time + Vector3.down * (4f * time * time);
                    pieces[i].transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f + time * 160f);
                    pieces[i].color = new Color(tint.r, tint.g, tint.b, 1f - time / 0.3f);
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
