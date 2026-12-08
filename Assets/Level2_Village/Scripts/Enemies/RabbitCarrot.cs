using UnityEngine;

public sealed class RabbitCarrot : MonoBehaviour
{
    public void Launch(Vector2 aim)
    {
        GetComponent<Rigidbody2D>().velocity = aim.normalized * 8f;
        RabbitSfx.Play("RabbitSqueak", 0.45f, 1.35f);
        RabbitSfx.Play("CarrotThrow", 0.35f, 1.5f);
        Destroy(gameObject, 6f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.isTrigger && (other.gameObject.layer == LayerMask.NameToLayer("Ground") ||
            other.gameObject.layer == LayerMask.NameToLayer("ground")))
        {
            RabbitSfx.Play("CarrotHit", 0.25f, 1.3f);
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        if (!other.CompareTag("Player")) return;
        var player = other.GetComponentInParent<VillagePlayerController>();
        if (player == null) return;
        player.HitByCarrot();
        var health = player.GetComponent<OneLastTime.Player.PlayerHealth>();
        if (health != null) health.TakeCombatHit(5, transform.position, this);
        RabbitSfx.Play("CarrotHit", 0.5f, 1.1f);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}

// Small sound helper for the rabbits and their carrots (clips live in Resources/Audio).
public static class RabbitSfx
{
    static AudioSource source;
    public static void Play(string clipName, float volume, float pitch)
    {
        var clip = Resources.Load<AudioClip>("Audio/" + clipName);
        if (clip == null) return;
        if (source == null)
        {
            var go = new GameObject("Rabbit Sounds");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
        }
        source.pitch = pitch * Random.Range(0.94f, 1.06f);
        source.PlayOneShot(clip, volume * OneLastTime.UI.GameMenu.SfxVolume);
    }
}
