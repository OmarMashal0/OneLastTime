using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class TempleIntroTrigger : MonoBehaviour
{
    [SerializeField] private TempleIntroZoom intro;
    [Min(0.01f)] public float targetSize = 7f;
    [Min(0.01f)] public float duration = 0.8f;

    void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (intro) intro.CheckPosition(other.attachedRigidbody);
    }
}
