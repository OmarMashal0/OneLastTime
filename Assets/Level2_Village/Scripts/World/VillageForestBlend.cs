using UnityEngine;

public sealed class VillageForestBlend : MonoBehaviour
{
    public Transform villageCamera;
    public SpriteRenderer[] forestLayers;
    public float startX = 156f;
    public float endX = 178f;

    private float[] opacity;
    private float lastBlend = -1f;

    private void Awake()
    {
        opacity = new float[forestLayers.Length];
        for (int i = 0; i < forestLayers.Length; i++) opacity[i] = forestLayers[i].color.a;
        LateUpdate();
    }

    private void LateUpdate()
    {
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startX, endX, villageCamera.position.x));
        if (Mathf.Approximately(lastBlend, blend)) return;
        lastBlend = blend;
        for (int i = 0; i < forestLayers.Length; i++)
        {
            SpriteRenderer layer = forestLayers[i];
            Color tint = layer.color;
            tint.a = opacity[i] * blend;
            layer.color = tint;
            layer.enabled = blend > 0f;
        }
    }
}
