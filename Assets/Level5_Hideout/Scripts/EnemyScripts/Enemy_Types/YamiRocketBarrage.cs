using System.Collections;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public class YamiRocketBarrage : MonoBehaviour
    {
        public Yami boss;
        public Transform[] muzzles;
        [SerializeField] private GameObject ammoPrefab;
        public Sprite warning;
        [Min(1)] public int damage = 34;

        [SerializeField, Min(0f)] private float openingDelay = 1.25f;
        [SerializeField, Min(0.1f)] private float warningDuration = 0.5f;
        [SerializeField, Min(0f)] private float reloadTime = 1.35f;

        private Collider2D playerBody;
        private Transform effects;
        private Coroutine barrage;

        public bool WarningActive { get; private set; }
        private bool CanFire => boss && playerBody && !boss.IntroHeld && !boss.IsDead && !boss.player.IsDead;

        private void Start()
        {
            playerBody = boss.player.GetComponent<Collider2D>();
            muzzles = System.Array.FindAll(muzzles, muzzle => muzzle != null);
            if (!ammoPrefab || muzzles.Length == 0 || !playerBody)
            {
                Debug.LogError("The rocket barrage needs an ammo prefab, a muzzle and the player collider.", this);
                enabled = false;
                return;
            }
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
            WarningActive = false;
            StopAllCoroutines();
            barrage = null;
            if (effects)
                foreach (Transform effect in effects)
                    Destroy(effect.gameObject);
        }

        private IEnumerator FireBursts()
        {
            if (openingDelay > 0f)
                yield return new WaitForSeconds(openingDelay);
            int launcher = 0;
            var warningDelay = new WaitForSeconds(warningDuration);
            var reloadDelay = new WaitForSeconds(reloadTime);
            while (CanFire)
            {
                Vector2 target = playerBody.bounds.center;
                var cue = CreateSprite("Rocket Warning", warning, target, 19);
                cue.transform.localScale = Vector3.one * 1.35f;
                WarningActive = true;
                yield return warningDelay;
                WarningActive = false;
                Destroy(cue.gameObject);
                if (!CanFire)
                    yield break;

                StartCoroutine(Fly(muzzles[launcher].position, target));
                launcher = (launcher + 1) % muzzles.Length;
                yield return reloadDelay;
            }
        }

        private IEnumerator Fly(Vector2 from, Vector2 target)
        {
            Vector2 direction = (target - from).normalized;
            if (direction == Vector2.zero)
                direction = Vector2.down;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.right, direction);
            GameObject shot = Instantiate(ammoPrefab, from, rotation, effects);
            var smoke = shot.GetComponent<ParticleSystem>();
            if (smoke)
            {
                var main = smoke.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                smoke.Play();
            }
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
            if (smoke)
            {
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                shot.GetComponent<SpriteRenderer>().enabled = false;
                Destroy(shot, 0.6f);
            }
            else
            {
                Destroy(shot);
            }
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
