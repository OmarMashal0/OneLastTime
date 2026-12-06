using UnityEngine;
using OneLastTime.Player;

namespace OneLastTime.Interaction
{
    // A medicine gourd. It floats gently with a soft green halo and little rising motes so it reads as
    // "healing" from across the room; touching it stores one dose (use it with the Heal key).
    [RequireComponent(typeof(Collider2D))]
    public sealed class HealingPickup : MonoBehaviour
    {
        [SerializeField] private float bobHeight = 0.07f;
        [SerializeField] private float bobSpeed = 2f;
        static readonly Color Green = new Color(0.55f, 0.95f, 0.5f);

        Vector3 origin;
        string id;
        bool picked;
        SpriteRenderer halo, art;
        float nextMote;

        void Start()
        {
            origin = transform.localPosition;
            id = gameObject.scene.path + ":" + transform.position.ToString("F3");
            if (PlayerHealing.WasCollected(id)) { Destroy(gameObject); return; }
            art = GetComponentInChildren<SpriteRenderer>();

            halo = new GameObject("Halo").AddComponent<SpriteRenderer>();
            halo.transform.SetParent(transform, false);
            halo.sprite = OneLastTime.UI.MainMenuAmbience.SoftBlob();
            halo.transform.localScale = Vector3.one * 2.2f;
            if (art != null)
            {
                halo.sortingLayerID = art.sortingLayerID;
                halo.sortingOrder = art.sortingOrder - 1;
            }
            nextMote = Random.value;
        }

        void Update()
        {
            float t = Time.time;
            transform.localPosition = origin + Vector3.up * (Mathf.Sin(t * bobSpeed) * bobHeight);
            if (art != null) art.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * bobSpeed * 0.5f) * 4f);
            if (halo != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);
                halo.color = new Color(Green.r, Green.g, Green.b, 0.18f + 0.14f * pulse);
                halo.transform.localScale = Vector3.one * (2f + 0.3f * pulse);
            }
            if (t >= nextMote)
            {
                nextMote = t + Random.Range(0.35f, 0.7f);
                OneLastTime.Effects.ActionFeedback.Mote(transform.position + new Vector3(Random.Range(-0.3f, 0.3f), -0.2f, 0f),
                    new Color(0.7f, 1f, 0.6f, 0.8f));
            }
        }

        void OnTriggerEnter2D(Collider2D other) => TryCollect(other);
        void OnTriggerStay2D(Collider2D other) => TryCollect(other);

        void TryCollect(Collider2D other)
        {
            if (picked || GameInput.Blocked || Time.timeScale <= 0f) return;
            var healing = other.GetComponentInParent<PlayerHealing>();
            if (healing == null) return;
            picked = true;
            GetComponent<Collider2D>().enabled = false;
            if (PlayerHealing.Collect(id))
            {
                OneLastTime.Systems.AudioManager.Play(OneLastTime.Systems.Sfx.KeyPickup, 0.55f);
                OneLastTime.Effects.ActionFeedback.Burst(transform.position, Green, 10);
                OneLastTime.Effects.ActionFeedback.Ring(transform.position, new Color(0.7f, 1f, 0.6f, 0.9f), 0.8f);
                var hud = healing.GetComponent<OneLastTime.UI.PlayerHUD>();
                if (hud == null || !hud.ShowMedicinePickup(transform.position, art != null ? art.sprite : healing.Icon))
                    OneLastTime.Effects.ActionFeedback.Popup(transform.position + Vector3.up * 0.6f,
                        "MEDICINE +1", new Color(0.75f, 0.95f, 0.6f));
            }
            Destroy(gameObject);
        }
    }
}
