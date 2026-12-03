using UnityEngine;

public class DespawnReina : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.tag == "Reina")
        {
            Destroy(other.gameObject);
        }
    }
}
