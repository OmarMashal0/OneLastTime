using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(PlayableDirector))]
public sealed class EndingChoice : MonoBehaviour
{
    [SerializeField] private GameObject choices;
    [SerializeField] private GameObject skipButton;
    [SerializeField] private float decisionTime;
    [SerializeField] private float spareTime;
    [SerializeField] private float killTime;
    [SerializeField] private float reunionTime;
    [SerializeField] private GameObject yamiTimelineActor;
    [SerializeField] private GameObject yamiSparedPose;

    [Header("Kill strike")]
    [SerializeField] private float hitStop = 0.12f;
    [SerializeField] private float flashHold = 0.22f;
    [SerializeField] private float flashFade = 0.45f;
    [SerializeField] private float deathFps = 10f;

    [Header("Close framing during the duel")]
    [SerializeField] private float duelSize = 7f;
    [SerializeField] private float duelSizeEnd = 6.2f;
    [SerializeField] private Vector2 duelCenter = new Vector2(-105.4f, -1.2f);
    [SerializeField] private float framingHandoff = 1.2f;

    private PlayableDirector director;
    private bool waiting;
    private bool chosen;
    private bool spared;
    private bool killed;
    private Camera cam;
    private Transform yamiRig;
    private SpriteRenderer yamiBody, ryuBody;
    [SerializeField] private Sprite[] deathFrames;
    private float deathClock = -1f;
    private Vector3 yamiStandPos, yamiStandScale;
    private bool yamiFlip;
    private Vector3 shake;

    private void Awake()
    {
        director = GetComponent<PlayableDirector>();
        choices.SetActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cam = Camera.main;
        foreach (var t in FindObjectsOfType<Transform>(true))
        {
            if (t.name.StartsWith("Yami") && t.name.Contains("grounded fall rig")) yamiRig = t;
            else if (t.name == "Ryu" && t.parent != null && t.parent.name == "Ryu movement") ryuBody = t.GetComponent<SpriteRenderer>();
        }
        if (yamiRig != null && yamiRig.childCount > 0) yamiBody = yamiRig.GetChild(0).GetComponent<SpriteRenderer>();
        if (yamiSparedPose != null)
        {
            yamiStandPos = yamiSparedPose.transform.position;
            yamiStandScale = yamiSparedPose.transform.localScale;
            var sr = yamiSparedPose.GetComponent<SpriteRenderer>();
            if (sr != null) yamiFlip = sr.flipX;
        }
    }

    private void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Frame;
    private void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Frame;

    // The timeline camera holds a very wide shot; frame the duel closer, then follow Ryu to his family.
    // Applied right before rendering so neither the timeline nor the follow script can override it.
    private Vector3 framed;
    private float framedSize;
    private void Frame(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam) return;
        float t = (float)director.time;
        Vector3 target; float size;
        if (t < reunionTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (float)decisionTime));
            size = Mathf.Lerp(duelSize, duelSizeEnd, k);
            target = new Vector3(duelCenter.x, duelCenter.y + (size - duelSize) * 0.5f, cam.transform.position.z);
        }
        else
        {
            size = duelSize;
            float x = ryuBody != null ? ryuBody.transform.position.x + 2.6f : duelCenter.x;
            target = new Vector3(Mathf.Max(duelCenter.x, x), duelCenter.y, cam.transform.position.z);
        }
        if (framedSize <= 0f) { framed = target; framedSize = size; }
        float follow = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, framingHandoff * 0.25f));
        framed = Vector3.Lerp(framed, target, follow);
        framedSize = Mathf.Lerp(framedSize, size, follow);
        cam.orthographicSize = framedSize;
        cam.transform.position = framed + shake;
    }

    private void LateUpdate()
    {

        if (killed && yamiRig != null && yamiBody != null)
        {
            // Yami stays where he knelt and plays his death animation, holding the last frame on the floor.
            yamiRig.rotation = Quaternion.identity;
            yamiRig.position = yamiStandPos;
            yamiBody.transform.localPosition = Vector3.zero;
            yamiBody.transform.localRotation = Quaternion.identity;
            yamiBody.transform.localScale = yamiStandScale;
            yamiBody.flipX = yamiFlip;
            yamiBody.enabled = true;
            yamiBody.color = Color.white;
            yamiBody.sortingOrder = Mathf.Min(yamiBody.sortingOrder, 7);
            if (deathFrames != null && deathFrames.Length > 0 && deathClock >= 0f)
            {
                deathClock += Time.deltaTime;
                int f = Mathf.Min(deathFrames.Length - 1, (int)(deathClock * deathFps));
                yamiBody.sprite = deathFrames[f];
            }
        }
    }

    private void Update()
    {
        if (!chosen && !waiting && director.time >= decisionTime)
        {
            ShowChoice();
        }
        else if (spared && director.time >= killTime - 0.15)
        {
            spared = false;
            Seek(reunionTime);
        }

        if (!waiting && director.state == PlayState.Playing && Time.timeScale > 0f &&
            RyuDialoguePanel.AdvancePressed)
            SkipLine();
    }

    public void SkipToChoice()
    {
        if (!waiting && !chosen)
            ShowChoice();
    }

    public void Spare() => Choose(true);
    public void Kill() => Choose(false);

    private void ShowChoice()
    {
        waiting = true;
        director.Pause();
        Seek(decisionTime);
        skipButton.SetActive(false);
        choices.SetActive(true);
    }

    private void SkipLine()
    {
        if (!(director.playableAsset is TimelineAsset timeline))
            return;

        double time = director.time;
        foreach (TrackAsset track in timeline.GetOutputTracks())
        {
            if (!(track is AudioTrack) || !track.name.EndsWith(" VO", StringComparison.Ordinal))
                continue;

            foreach (TimelineClip clip in track.GetClips())
            {
                if (time < clip.start || time >= clip.end)
                    continue;

                Seek(clip.end + 0.001);
                return;
            }
        }
    }

    private void Choose(bool spare)
    {
        if (!waiting || chosen)
            return;

        chosen = true;
        spared = spare;
        choices.SetActive(false);
        if (spare)
        {
            yamiTimelineActor.SetActive(false);
            yamiSparedPose.SetActive(true);
            Seek(spareTime);
            director.Resume();
        }
        else
        {
            StartCoroutine(KillStrike());
        }
    }

    // Ryu's final cut: hit-stop, the world goes white except Ryu, Yami, the cut and the blood, then Yami falls.
    private IEnumerator KillStrike()
    {
        Seek(killTime);
        director.Resume();
        killed = true;
        deathClock = 0f;
        while (director.time < killTime + 0.12) yield return null;

        string top = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
        var white = MakeQuad("Strike flash", Color.white, top, 100);
        white.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
        white.transform.localScale = new Vector3(cam.orthographicSize * 4f * cam.aspect, cam.orthographicSize * 4f, 1f);

        var lifted = new List<(SpriteRenderer sr, string layer, int order, Material mat)>();
        foreach (var sr in new[] { ryuBody, yamiBody })
            if (sr != null) { lifted.Add((sr, sr.sortingLayerName, sr.sortingOrder, sr.sharedMaterial)); sr.sortingLayerName = top; sr.sortingOrder = 101; sr.sharedMaterial = white.sharedMaterial; }

        Vector3 hit = (yamiBody != null ? yamiBody.bounds.center : yamiStandPos);
        Vector3 from = ryuBody != null ? ryuBody.bounds.center : hit + Vector3.left * 3f;
        var cut = MakeQuad("Strike cut", new Color(0.05f, 0.02f, 0.03f), top, 103);
        Vector3 dir = (hit - from); dir.y = 0f;
        cut.transform.position = (from + hit) * 0.5f + Vector3.up * 0.2f;
        cut.transform.rotation = Quaternion.Euler(0, 0, -12f);
        cut.transform.localScale = new Vector3(dir.magnitude + 3.5f, 0.16f, 1f);
        var blood = SpawnBlood(hit, top);

        Time.timeScale = 0f;
        StartCoroutine(Shake(0.35f, 0.35f));
        yield return new WaitForSecondsRealtime(hitStop);
        Time.timeScale = 1f;
        yield return new WaitForSecondsRealtime(flashHold);

        for (float t = 0; t < flashFade; t += Time.unscaledDeltaTime)
        {
            float a = 1f - t / flashFade;
            white.color = new Color(1, 1, 1, a);
            var c = cut.color; c.a = a; cut.color = c;
            yield return null;
        }
        Destroy(white.gameObject);
        Destroy(cut.gameObject);
        foreach (var l in lifted) { l.sr.sortingLayerName = l.layer; l.sr.sortingOrder = l.order; l.sr.sharedMaterial = l.mat; }
        yield return new WaitForSeconds(1.5f);
        foreach (var b in blood) if (b != null) Destroy(b.gameObject);
    }

    private IEnumerator Shake(float time, float strength)
    {
        for (float t = 0; t < time; t += Time.unscaledDeltaTime)
        {
            float s = strength * (1f - t / time);
            shake = new Vector3(UnityEngine.Random.Range(-s, s), UnityEngine.Random.Range(-s, s), 0f);
            yield return null;
        }
        shake = Vector3.zero;
    }

    private List<SpriteRenderer> SpawnBlood(Vector3 at, string layer)
    {
        var list = new List<SpriteRenderer>();
        for (int i = 0; i < 26; i++)
        {
            var d = MakeQuad("Blood", new Color(UnityEngine.Random.Range(0.55f, 0.8f), 0.02f, 0.04f), layer, 102);
            float s = UnityEngine.Random.Range(0.07f, 0.17f);
            d.transform.localScale = new Vector3(s, s, 1f);
            d.transform.position = at + (Vector3)UnityEngine.Random.insideUnitCircle * 0.25f;
            list.Add(d);
            StartCoroutine(Fly(d.transform, new Vector2(UnityEngine.Random.Range(1.5f, 7f), UnityEngine.Random.Range(-1f, 5f))));
        }
        return list;
    }

    private static IEnumerator Fly(Transform t, Vector2 v)
    {
        float floor = t.position.y - 1.6f;
        while (t != null && t.position.y > floor)
        {
            v.y -= 18f * Time.unscaledDeltaTime;
            t.position += (Vector3)(v * Time.unscaledDeltaTime * (Time.timeScale > 0f ? 1f : 0.15f));
            yield return null;
        }
    }

    private static Sprite pixel;
    private static Material unlit;
    private static SpriteRenderer MakeQuad(string name, Color color, string layer, int order)
    {
        if (pixel == null)
        {
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white); tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        if (unlit == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            unlit = new Material(sh);
        }
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sharedMaterial = unlit;
        sr.sprite = pixel; sr.color = color; sr.sortingLayerName = layer; sr.sortingOrder = order;
        return sr;
    }

    private void Seek(double time)
    {
        director.time = Math.Min(time, director.duration);
        director.Evaluate();
    }
}
