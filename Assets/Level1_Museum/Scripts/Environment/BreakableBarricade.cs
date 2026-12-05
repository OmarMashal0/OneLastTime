using System.Collections;
using OneLastTime.Combat;
using UnityEngine;

namespace OneLastTime.Interaction
{
    public class BreakableBarricade : MonoBehaviour, IDamageable
    {
        private const int HitsToBreak = 3;
        [SerializeField] private SpriteRenderer damagedPot;
        [SerializeField] private Transform rack;
        [SerializeField] private Sprite crackSprite;
        [SerializeField] private Sprite chipSprite;

        private int hitsTaken;
        private Coroutine shake;
        private Vector3 restingPosition;
        private SpriteRenderer crack;

        public bool IsDead { get; private set; }

        private void Awake()
        {
            restingPosition = transform.localPosition;
        }

        public void TakeDamage(int damage)
        {
            if (IsDead || damage <= 0) return;

            hitsTaken++;
            if (shake != null)
            {
                StopCoroutine(shake);
                shake = null;
                transform.localPosition = restingPosition;
            }

            if (hitsTaken < HitsToBreak)
            {
                ShowDamage();
                OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.BarricadeHit);
                shake = StartCoroutine(ShakeInPlace());
                return;
            }

            IsDead = true;
            if (crack != null) crack.gameObject.SetActive(false);
            foreach (var blocker in GetComponentsInChildren<Collider2D>())
            {
                blocker.enabled = false;
            }

            OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.BarricadeBreak);
            StartCoroutine(ScatterPieces());
        }

        private void ShowDamage()
        {
            if (hitsTaken == 1 && damagedPot != null && crackSprite != null)
            {
                var mark = new GameObject("Pot Crack");
                mark.transform.SetParent(damagedPot.transform, false);
                mark.transform.localPosition = new Vector3(-0.43f, -0.45f);
                crack = mark.AddComponent<SpriteRenderer>();
                crack.sprite = crackSprite;
                crack.sortingLayerID = damagedPot.sortingLayerID;
                crack.sortingOrder = damagedPot.sortingOrder + 1;
            }
            else if (hitsTaken == 2)
            {
                if (rack != null) rack.RotateAround(rack.TransformPoint(Vector3.left * 3.25f), Vector3.forward, -7f);
                if (damagedPot != null && chipSprite != null) StartCoroutine(ScatterChips());
            }
        }

        private IEnumerator ScatterChips()
        {
            var pieces = new SpriteRenderer[5];
            Vector3 origin = crack != null ? crack.transform.position : damagedPot.transform.position;
            for (int i = 0; i < pieces.Length; i++)
            {
                var chip = new GameObject("Pot Chip");
                pieces[i] = chip.AddComponent<SpriteRenderer>();
                pieces[i].sprite = chipSprite;
                pieces[i].sortingLayerID = damagedPot.sortingLayerID;
                pieces[i].sortingOrder = damagedPot.sortingOrder + 2;
                Destroy(chip, 0.4f);
            }

            const float duration = 0.28f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                for (int i = 0; i < pieces.Length; i++)
                {
                    float angle = (i * 50f + 12f) * Mathf.Deg2Rad;
                    Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
                    pieces[i].transform.position = origin + direction * t * 0.65f + Vector3.down * (0.55f * t * t);
                    pieces[i].transform.localRotation = Quaternion.Euler(0f, 0f, i * 39f + t * 160f);
                    pieces[i].color = new Color(1f, 1f, 1f, 1f - t);
                }
                yield return null;
            }

            foreach (var piece in pieces) Destroy(piece.gameObject);
        }

        private IEnumerator ShakeInPlace()
        {
            float strength = 0.08f * hitsTaken;
            float duration = 0.16f + 0.04f * hitsTaken;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float progress = elapsed / duration;
                float offset = Mathf.Sin(progress * Mathf.PI * 6f) * strength * (1f - progress);
                transform.localPosition = restingPosition + Vector3.right * offset;
                yield return null;
                elapsed += Time.deltaTime;
            }

            transform.localPosition = restingPosition;
            shake = null;
        }

        private IEnumerator ScatterPieces()
        {
            const float duration = 0.48f;
            var pieces = GetComponentsInChildren<SpriteRenderer>();
            var positions = new Vector3[pieces.Length];
            var rotations = new Quaternion[pieces.Length];
            var colors = new Color[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                positions[i] = pieces[i].transform.localPosition;
                rotations[i] = pieces[i].transform.localRotation;
                colors[i] = pieces[i].color;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float progress = elapsed / duration;
                for (int i = 0; i < pieces.Length; i++)
                {
                    float direction = (i % 2 == 0) ? -1f : 1f;
                    float distance = 0.55f + 0.2f * (i % 3);
                    var piece = pieces[i].transform;
                    piece.localPosition = positions[i] + new Vector3(
                        direction * distance * progress,
                        1.5f * progress - 2.8f * progress * progress,
                        0f);
                    piece.localRotation = rotations[i] * Quaternion.Euler(0f, 0f, direction * 95f * progress);

                    Color color = colors[i];
                    color.a *= 1f - Mathf.InverseLerp(0.3f, 1f, progress);
                    pieces[i].color = color;
                }

                yield return null;
                elapsed += Time.deltaTime;
            }

            gameObject.SetActive(false);
        }
    }
}
