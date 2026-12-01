using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

public class FlashbackTriggered : MonoBehaviour
{
    [SerializeField]
    private GameObject FlashbackEnv;
    [SerializeField]
    private GameObject currentBackground;
    [SerializeField]
    private float flashbackDuration = 6f;
    private float flashbackTime = 0.0f;

    private bool hasTriggered = false;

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

        yield return new WaitForSeconds(flashbackDuration);

        FlashbackEnv.SetActive(false);
        currentBackground.SetActive(true);
    }
}
