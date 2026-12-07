using System.Collections;
using UnityEngine;

public sealed class WellRabbit : VillageEnemy
{
    [SerializeField] private Sprite[] hopFrames;
    [SerializeField] private Sprite throwPose;
    [SerializeField] private RabbitCarrot carrotPrefab;
    [SerializeField, Min(0.5f)] private float throwInterval = 4.5f;
    [SerializeField] private AudioClip hitSound;
    private int hitsRemaining = 20;
    private SpriteRenderer rabbitSprite;
    private Color restingColor;
    private Coroutine hitFlash;

    [SerializeField] private Transform shootingPoint;

    private void Awake()
    {
        rabbitSprite = GetComponent<SpriteRenderer>();
        restingColor = rabbitSprite.color;
    }

    private Vector2 GetShootingPosition(float facing)
    {
        Vector3 position = shootingPoint.position;
        if (facing < 0f) position.x = 2f * transform.position.x - position.x;
        return position;
    }

    public override void TakeHit() => TakeDamage(1);

    public override void TakeDamage(int amount)
    {
        if (amount <= 0) return;
        if (hitsRemaining == 0) return;
        hitsRemaining = Mathf.Max(0, hitsRemaining - amount);
        if (hitSound != null) VillageAudioManager.Instance?.PlayEffect(hitSound);

        if (hitsRemaining == 0)
        {
            StopAllCoroutines();
            GetComponent<Collider2D>().enabled = false;
        }
        else if (hitFlash != null)
        {
            StopCoroutine(hitFlash);
        }

        hitFlash = StartCoroutine(FlashOnHit());
    }

    private IEnumerator FlashOnHit()
    {
        var impactColor = new Color(1f, 0.12f, 0.16f, restingColor.a);
        const float duration = 0.16f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            rabbitSprite.color = Color.Lerp(impactColor, restingColor, elapsed / duration);
            yield return null;
        }

        rabbitSprite.color = restingColor;
        hitFlash = null;
        if (hitsRemaining > 0) yield break;

        PixelSparks.Spawn(rabbitSprite, rabbitSprite.bounds.center);
        Destroy(gameObject);
    }

    public IEnumerator ChasePlayer(Collider2D target, float floor)
    {
        SpriteRenderer rabbit = GetComponent<SpriteRenderer>();
        var player = target.GetComponentInParent<VillagePlayerController>();
        Vector2 rim = transform.position;
        float side = target.bounds.center.x < rim.x ? -1f : 1f;
        rabbit.flipX = side < 0f;
        float x = rim.x + side * 1.1f;
        float nextThrow = Time.time + throwInterval;
        float emerged = Time.time;
        while (Time.time - emerged < 0.55f)
        {
            float t = (Time.time - emerged) / 0.55f;
            rabbit.sprite = hopFrames[t < 0.18f ? 2 : t < 0.58f ? 3 : 4];
            rabbit.transform.position = Vector2.Lerp(rim, new Vector2(x, floor), t)
                + Vector2.up * (3.6f * t * (1f - t));
            yield return null;
        }

        rabbit.transform.position = new Vector2(x, floor);
        rabbit.sprite = hopFrames[5];
        yield return new WaitForSeconds(0.08f);

        const float strideDuration = 0.46f;
        const float windup = 0.32f;
        for (int shot = 0; shot < 6 && target != null; shot++)
        {
            while (target != null)
            {
                if (player != null && player.IsMovementLocked)
                {
                    rabbit.sprite = hopFrames[0];
                    nextThrow = Mathf.Max(nextThrow + Time.deltaTime, Time.time + windup);
                    yield return null;
                    continue;
                }

                if (Time.time >= nextThrow) break;

                float dx = target.bounds.center.x - x;
                if (Mathf.Abs(dx) > 0.05f) side = Mathf.Sign(dx);
                rabbit.flipX = side < 0f;
                float timeToThrow = nextThrow - Time.time;
                if (Mathf.Abs(dx) > 2.45f && timeToThrow >= strideDuration + windup)
                {
                    float landingX = Mathf.MoveTowards(x, target.bounds.center.x - side * 2.4f, 1.65f);
                    yield return Hop(rabbit, x, landingX, floor, strideDuration);
                    x = landingX;
                    continue;
                }
                rabbit.sprite = timeToThrow <= windup ? throwPose : hopFrames[0];
                yield return null;
            }
            if (target == null) break;
            Vector2 release = GetShootingPosition(side);
            ThrowCarrot(release, (Vector2)target.bounds.center - release);
            rabbit.sprite = hopFrames[1];
            nextThrow += throwInterval;
            yield return new WaitForSeconds(0.18f);
        }
        Destroy(rabbit.gameObject);
    }

    private IEnumerator Hop(SpriteRenderer rabbit, float startX, float endX, float floor, float duration)
    {
        float start = Time.time;
        float height = Mathf.Min(0.38f, Mathf.Abs(endX - startX) * 0.35f);
        while (Time.time - start < duration)
        {
            float phase = (Time.time - start) / duration;
            float flight = Mathf.Clamp01((phase - 0.24f) / 0.58f);
            rabbit.transform.position = new Vector2(Mathf.Lerp(startX, endX, flight),
                floor + 4f * height * flight * (1f - flight));
            int frame = Mathf.Min((int)(phase * 6f), 5);
            rabbit.sprite = hopFrames[frame];
            yield return null;
        }
        rabbit.transform.position = new Vector2(endX, floor);
        rabbit.sprite = hopFrames[5];
    }

    private void ThrowCarrot(Vector2 origin, Vector2 aim)
    {
        Quaternion rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
        RabbitCarrot projectile = Instantiate(carrotPrefab, origin, rotation);
        projectile.Launch(aim);
    }
}
