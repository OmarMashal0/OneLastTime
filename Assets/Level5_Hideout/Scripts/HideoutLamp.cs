using UnityEngine;

public class HideoutLamp : MonoBehaviour
{
    public SpriteRenderer fixture;
    public GameObject glow;
    public Color litColor = new Color(1f, 0.82f, 0.58f);
    public Color darkColor = new Color(0.38f, 0.35f, 0.43f);
    public float secondsOn = 3f;
    public float secondsOff = 1f;
    public float startOffset;
    public Transform hanger;
    public float swayDegrees = 7f;
    public float swaySeconds = 3.5f;

    private void Start()
    {
        Update();
    }

    private void Update()
    {
        // Give each lamp a different offset so the whole room never blinks together.
        float time = Time.timeSinceLevelLoad + startOffset;
        float cycle = Mathf.Repeat(time, secondsOn + secondsOff);
        bool lit = cycle < secondsOn;
        fixture.color = lit ? litColor : darkColor;
        if (glow.activeSelf != lit)
            glow.SetActive(lit);

        // Rotate the ceiling mount so the cord, lantern, and glow swing together.
        if (hanger != null)
        {
            float angle = Mathf.Sin(time * 2f * Mathf.PI / swaySeconds) * swayDegrees;
            hanger.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
