using UnityEngine;

public class TempleHallAmbient : MonoBehaviour
{
    public Transform architecture;
    public Transform displays;
    public Color ambientTint = new Color(0.63f, 0.65f, 0.76f, 1f);

    private void Awake()
    {
        // Only scenery gets the nighttime tint. Characters and UI keep their own colors.
        ApplyAmbient(architecture);
        ApplyAmbient(displays);
    }

    private void ApplyAmbient(Transform group)
    {
        foreach (SpriteRenderer sprite in group.GetComponentsInChildren<SpriteRenderer>(true))
            sprite.color *= ambientTint;
    }
}
