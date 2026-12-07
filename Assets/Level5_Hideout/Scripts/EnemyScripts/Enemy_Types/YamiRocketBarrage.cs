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
        [Min(1)] public int damage = 20;

        [SerializeField, Min(1f)] private float rocketSpeed = 9.6f;
        [SerializeField, Range(1f, 90f)] private float turnSpeed = 10f;
        [SerializeField, Range(0f, 90f)] private float maxTurnAngle = 18f;
        [SerializeField, Min(0f)] private float openingDelay = 1.25f;
        [SerializeField, Min(0.1f)] private float warningDuration = 0.5f;
        [SerializeField, Min(0f)] private float reloadTime = 1.35f;

        private Collider2D playerBody;
        private Transform effects;
        private Coroutine barrage;
        private Material exhaustMaterial;
        private Transform[] hinges;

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
            hinges = new Transform[muzzles.Length];
            for (int i = 0; i < muzzles.Length; i++)
            {
                Transform launcher = muzzles[i].parent;
                var renderer = launcher.GetComponent<SpriteRenderer>();
                var hinge = launcher.Find("Hinge");
                if (hinge == null)
                {
                    Debug.LogError("Rocket launcher needs its Base and Hinge prefab parts.", launcher);
                    enabled = false;
                    return;
                }
                foreach (var part in launcher.GetComponentsInChildren<SpriteRenderer>())
                    if (part != renderer) part.flipX = renderer.flipX;
                muzzles[i].SetParent(hinge, true);
                hinges[i] = hinge;
            }
        }

        private void Update()
        {
            if (CanFire)
                for (int i = 0; i < hinges.Length; i++)
                {
                    Vector2 barrel = muzzles[i].position - hinges[i].position;
                    Vector2 aim = playerBody.bounds.center - hinges[i].position;
                    float angle = Vector2.SignedAngle(barrel, aim);
                    hinges[i].Rotate(0f, 0f, Mathf.Clamp(angle, -65f * Time.deltaTime, 65f * Time.deltaTime));
                }
            if (CanFire && barrage == null)
                barrage = StartCoroutine(FireBursts());
            else if (!CanFire && barrage != null)
                ClearBarrage();
        }

        private void OnDisable() => ClearBarrage();
        private void OnDestroy() { if (exhaustMaterial != null) Destroy(exhaustMaterial); }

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
                while (CanFire && boss.BreathingRoom) yield return null;
                if (!CanFire) yield break;
                Vector2 target = playerBody.bounds.center;
                var cue = CreateSprite("Rocket Warning", warning, target, 19);
                cue.transform.localScale = Vector3.one * 1.35f;
                WarningActive = true;
                yield return warningDelay;
                WarningActive = false;
                Destroy(cue.gameObject);
                if (!CanFire)
                    yield break;
                if (boss.BreathingRoom) { yield return reloadDelay; continue; }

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
            Vector2 initialDirection = direction;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.right, direction);
            GameObject shot = Instantiate(ammoPrefab, from, rotation, effects);
            var smoke = shot.GetComponent<ParticleSystem>();
            if (smoke)
            {
                var main = smoke.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                smoke.Play();
            }
            var trail = shot.GetComponent<TrailRenderer>();
            if (trail == null) trail = shot.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.startWidth = 0.22f;
            trail.endWidth = 0.03f;
            trail.minVertexDistance = 0.08f;
            trail.startColor = new Color(0.9f, 0.72f, 0.42f, 0.7f);
            trail.endColor = new Color(0.34f, 0.34f, 0.34f, 0f);
            if (exhaustMaterial == null) exhaustMaterial = new Material(Shader.Find("Sprites/Default"));
            trail.sharedMaterial = exhaustMaterial;
            trail.sortingLayerName = "player_ryu";
            trail.sortingOrder = 17;
            float remaining = Vector2.Distance(from, target) + 3f;
            while (CanFire && remaining > 0f)
            {
                Vector2 point = shot.transform.position;
                if (Vector2.Distance(point, playerBody.ClosestPoint(point)) <= 0.25f)
                {
                    boss.ApplyEncounterDamage(damage, point);
                    break;
                }
                yield return null;
                Vector2 desired = ((Vector2)playerBody.bounds.center - (Vector2)shot.transform.position).normalized;
                float initialAngle = Mathf.Atan2(initialDirection.y, initialDirection.x) * Mathf.Rad2Deg;
                float desiredOffset = Mathf.Clamp(Vector2.SignedAngle(initialDirection, desired), -maxTurnAngle, maxTurnAngle);
                float currentAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                float angle = Mathf.MoveTowardsAngle(currentAngle, initialAngle + desiredOffset, turnSpeed * Time.deltaTime) * Mathf.Deg2Rad;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                shot.transform.rotation = Quaternion.FromToRotation(Vector3.right, direction);
                float step = Mathf.Min(remaining, rocketSpeed * Time.deltaTime, 0.65f);
                shot.transform.position += (Vector3)(direction * step);
                remaining -= step;
            }
            trail.emitting = false;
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
