using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(BoxCollider2D), typeof(ShadowCaster2D))]
public class FacadeFader : MonoBehaviour
{
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.7f;
    [SerializeField, Min(0f)] private float fadeInDuration = 0.5f;
    [SerializeField] private bool fadeBackWhenLeaving = true;
    [SerializeField, Range(0f, 1f)] private float targetAlpha;
    [SerializeField] private List<SpriteRenderer> panels = new List<SpriteRenderer>();
    [SerializeField] private Rigidbody2D playerFallback;

    private BoxCollider2D zone;
    private ShadowCaster2D caster;
    private Rigidbody2D player;
    private float[] originalAlpha;
    private Vector2 previousPosition;
    private float progress;
    private bool initialized;
    private bool entered;

    void Reset()
    {
        GetComponentsInChildren(true, panels);
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void Awake()
    {
        zone = GetComponent<BoxCollider2D>();
        caster = GetComponent<ShadowCaster2D>();
        GetComponentsInChildren(true, panels);
        originalAlpha = new float[panels.Count];
        for (int i = 0; i < panels.Count; i++) originalAlpha[i] = panels[i].color.a;
    }

    void OnEnable()
    {
        initialized = false;
        entered = false;
    }

    void LateUpdate()
    {
        if (!player || !player.gameObject.activeInHierarchy)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            player = tagged ? tagged.GetComponentInParent<Rigidbody2D>() : null;
            if (!player) player = playerFallback;
            initialized = false;
            if (!player || !player.gameObject.activeInHierarchy) return;
        }

        Vector2 position = player.worldCenterOfMass;
        bool inside = zone.OverlapPoint(position);
        entered |= inside;
        float goal = inside || (entered && !fadeBackWhenLeaving) ? 1f : 0f;
        // A checkpoint reposition can bypass trigger callbacks and the whole doorway.
        float travel = player.velocity.magnitude * (Time.deltaTime + Time.fixedDeltaTime);
        bool relocated = Vector2.Distance(position, previousPosition) > travel + 2f;
        float duration = goal == 1f ? fadeOutDuration : fadeInDuration;
        float next = !initialized || relocated || duration <= 0f ? goal
            : Mathf.MoveTowards(progress, goal, Time.deltaTime / duration);
        previousPosition = position;
        if (initialized && next == progress) return;
        initialized = true;
        progress = next;

        float opacity = Mathf.Lerp(1f, targetAlpha, Mathf.SmoothStep(0f, 1f, progress));
        caster.enabled = opacity > 0f;
        for (int i = 0; i < panels.Count; i++)
        {
            Color color = panels[i].color;
            color.a = originalAlpha[i] * opacity;
            panels[i].color = color;
        }
    }
}
