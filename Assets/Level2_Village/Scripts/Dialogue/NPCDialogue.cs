using UnityEngine;

public sealed class NPCDialogue : MonoBehaviour
{
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private Rigidbody2D player;

    [SerializeField, TextArea] private string question;
    [SerializeField, TextArea] private string warning;

    [SerializeField] private UnityEngine.UI.RawImage prompt;
    [SerializeField] private Sprite[] portraitFrames;
    [SerializeField] private bool villagerFirst;
    [SerializeField] private bool completesWarning;
    [System.Serializable]
    public struct Line
    {
        public bool villagerSpeaks;
        [TextArea] public string text;
    }

    [SerializeField] private Line[] followingLines;
    [SerializeField] private UnityEngine.Events.UnityEvent onCompleted;
    public int LineCount => 2 + (followingLines?.Length ?? 0);
    public Line FollowingLine(int index) => followingLines[index - 2];

    public bool Completed { get; private set; }
    public void Complete()
    {
        if (Completed) return;
        Completed = true;
        onCompleted?.Invoke();
        if (completesWarning) VillageHUD.CompleteWarning();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.attachedRigidbody == player) dialogueManager.EnterRange(this, question, warning, prompt, portraitFrames, villagerFirst);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.attachedRigidbody == player) dialogueManager.ExitRange(this);
    }
}
