using System.Collections;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public class YamiRocketBarrage : MonoBehaviour
    {
        public Yami boss;
        public Transform[] muzzles;
        public Sprite rocket;
        public Sprite warning;
        [Min(1)] public int damage = 34;

        private Collider2D playerBody;
        private Transform effects;
        private Coroutine barrage;

        private bool CanFire => !boss.IsDead && !boss.player.IsDead;

        private void Start()
        {
            playerBody = boss.player.GetComponent<Collider2D>();
            effects = new GameObject("Rocket Effects").transform;
            effects.SetParent(transform, false);
        }

        private void Update()
        {
            if (CanFire && barrage == null)
                barrage = StartCoroutine(FireBursts());
            else if (!CanFire && barrage != null)
                ClearBarrage();
        }

        private void OnDisable() => ClearBarrage();

        private void ClearBarrage()
        {
            StopAllCoroutines();
            barrage = null;
            if (effects)
                foreach (Transform effect in effects)
                    Destroy(effect.gameObject);
        }

        private IEnumerator FireBursts()
        {
            yield return new WaitForSeconds(5.5f);
            int launcher = 0;
            while (CanFire)
            {
                for (int shot = 0; shot < 3; shot++)
                {
                    Vector2 target = playerBody.bounds.center;
                    var cue = CreateSprite("Rocket Warning", warning, target, 19);
                    yield return new WaitForSeconds(0.5f);
                    Destroy(cue.gameObject);
                    if (!CanFire)
                        yield break;

                    StartCoroutine(Fly(muzzles[launcher].position, target));
                    launcher = (launcher + 1) % muzzles.Length;
                }
                yield return new WaitForSeconds(4.5f);
            }
        }

        private IEnumerator Fly(Vector2 from, Vector2 target)
        {
            Vector2 direction = (target - from).normalized;
            var shot = CreateSprite("Yami Rocket", rocket, from, 18);
            shot.transform.rotation = Quaternion.FromToRotation(Vector3.right, direction);
            float remaining = Vector2.Distance(from, target) + 3f;
            while (CanFire && remaining > 0f)
            {
                Vector2 point = shot.transform.position;
                if (Vector2.Distance(point, playerBody.ClosestPoint(point)) <= 0.35f)
                {
                    boss.ApplyEncounterDamage(damage, point);
                    break;
                }
                yield return null;
                float step = Mathf.Min(remaining, 22f * Time.deltaTime, 0.65f);
                shot.transform.position += (Vector3)(direction * step);
                remaining -= step;
            }
            Destroy(shot.gameObject);
        }

        private SpriteRenderer CreateSprite(string objectName, Sprite asset, Vector2 position, int order)
        {
            var renderer = new GameObject(objectName).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(effects);
            renderer.transform.position = position;
            renderer.sprite = asset;
            renderer.sortingLayerName = "player_ryu";
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
