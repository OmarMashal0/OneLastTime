using System.Collections;
using UnityEngine;

// Ryu's first line after the entrance collapses behind him: once the fade from
// the previous scene has lifted, he says the only way left is forward.
public class ArrivalThought : MonoBehaviour
{
    [SerializeField] string thought = "Only way is ahead.";
    [SerializeField]
    float delay = 1f;
    [SerializeField] float duration = 2.5f;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, delay));
        var dialogue = FindObjectOfType<RyuDialoguePanel>();
        if (!dialogue || dialogue.Showing)
            yield break;
        dialogue.Show(thought);
        yield return new WaitForSeconds(duration);
        dialogue.Hide();
    }
}
