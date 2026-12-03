using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TempleEntranceTrigger : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag == "Player")
        {
            LevelController.Instance.nextSceneTransition();
        }
    }
}
