using UnityEngine;
using UnityEngine.UI;
using NoticeboardRunes;

public sealed class VillageHUD : MonoBehaviour
{
    [SerializeField] private PlayerStats player;
    [SerializeField] private Image blade;
    [SerializeField] private Sprite[] damageStages;
    [SerializeField] private Image healthDrain;
    [SerializeField, Min(0.01f)] private float drainDuration = 0.45f;
    private float displayedHealth;
    private float drainStart;
    private float targetHealth;
    private float elapsed;

    private void Start()
    {
        displayedHealth = targetHealth = Mathf.Clamp01(player.Fraction);
        healthDrain.sprite = damageStages[0];
    }

    private void AnimateHealth(float health)
    {
        if (health != targetHealth)
        {
            drainStart = displayedHealth;
            targetHealth = health;
            elapsed = 0f;
        }

        if (health >= displayedHealth)
            displayedHealth = health;
        else
        {
            elapsed += Time.unscaledDeltaTime;
            displayedHealth = Mathf.SmoothStep(drainStart, health, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, drainDuration)));
        }

        healthDrain.enabled = displayedHealth > health + 0.0001f;
        healthDrain.fillAmount = Mathf.Lerp(0.17f, 0.9f, displayedHealth);
    }
    [SerializeField] private Image primary;
    [SerializeField] private Image secondary;
    [SerializeField] private Sprite[] primaryStages;
    [SerializeField] private Sprite[] secondaryStages;
    [SerializeField] private Sprite[] brainFrames;
    [SerializeField] private Image pearl;
    [SerializeField] private Image pedestal;
    [SerializeField, Range(0, 1)] private float sanity = 1f;
    public float Sanity => sanity;
    [SerializeField] private bool bossRoom;
    private static bool heardWarning;
    public void SetSanity(float normalized) => sanity = Mathf.Clamp01(normalized);
    public static void CompleteWarning() => heardWarning = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => heardWarning = false;

    private void Update()
    {
        if (blade != null && blade.gameObject.activeSelf && FindObjectOfType<OneLastTime.UI.PlayerHUD>() != null)
        {
            blade.gameObject.SetActive(false);
            if (pearl != null) pearl.gameObject.SetActive(false);
            if (pedestal != null) pedestal.transform.parent.gameObject.SetActive(false);
        }
        float health = Mathf.Clamp01(player.Fraction);
        blade.sprite = damageStages[Mathf.RoundToInt((1f - health) * (damageStages.Length - 1))];
        AnimateHealth(health);
        primary.sprite = primaryStages[(bossRoom ? WellBossEntrance.Defeated : heardWarning) ? 1 : 0];
        secondary.sprite = secondaryStages[ScrollHotbar.DecodedScrollCollected ? 1 : 0];
        pearl.sprite = brainFrames[(int)(Time.unscaledTime * 5f) % brainFrames.Length];
        float wave = Mathf.Sin(Time.unscaledTime * 2.4f);
        pedestal.fillAmount = sanity;
        pearl.rectTransform.localScale = Vector3.one * (1f + wave * 0.019f);
        pedestal.color = Color.Lerp(new Color(0.77f, 0.65f, 0.95f), Color.white, 0.5f + 0.5f * wave);
    }
}
