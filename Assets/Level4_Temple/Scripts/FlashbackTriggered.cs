using System.Collections;
using UnityEngine;

public class FlashbackTriggered : MonoBehaviour
{
    [SerializeField] private GameObject FlashbackEnv;
    [SerializeField] private GameObject currentBackground;
    [SerializeField] private float flashbackDuration = 6f;
    [SerializeField, Tooltip("Optional. Found or created on this object when empty.")]
    private FlashbackEffects flashbackEffects;

    private bool hasTriggered = false;

    void Start()
    {
        if (!flashbackEffects)
            flashbackEffects = FindObjectOfType<FlashbackEffects>();
        if (!flashbackEffects)
            flashbackEffects = gameObject.AddComponent<FlashbackEffects>();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag == "Player" && !hasTriggered)
        {
            StartCoroutine(FlashbackSequence());
        }
    }

    IEnumerator FlashbackSequence()
    {
        hasTriggered = true;

        FlashbackEnv.SetActive(true);
        currentBackground.SetActive(false);
        flashbackEffects.Play();

        yield return new WaitForSeconds(flashbackDuration);

        FlashbackEnv.SetActive(false);
        currentBackground.SetActive(true);
        flashbackEffects.Stop();
    }
}
