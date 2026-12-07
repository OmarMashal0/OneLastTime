using UnityEngine;

namespace Level5Hideout.Enemies
{
    [DefaultExecutionOrder(100)]
    public sealed class YamiRageVisuals : MonoBehaviour
    {
        private Yami boss;
        private SpriteRenderer art;
        private Collider2D body;
        private LineRenderer[] marks;
        private Material material;
        private float nextEmber, nextEcho;
        private bool wasEnraged;

        private void Awake()
        {
            boss = GetComponent<Yami>();
            art = GetComponent<SpriteRenderer>();
            body = GetComponent<Collider2D>();
        }

        private void CreateMarks()
        {
            material = new Material(Shader.Find("Sprites/Default"));
            marks = new LineRenderer[8];
            for (int i = 0; i < marks.Length; i++)
            {
                var line = new GameObject(i < 4 ? "Anger Outline" : "Anger Line").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = material;
                line.positionCount = 3;
                line.useWorldSpace = true;
                line.numCornerVertices = 0;
                line.numCapVertices = 0;
                line.sortingLayerID = art.sortingLayerID;
                line.sortingOrder = art.sortingOrder + (i < 4 ? 6 : 7);
                marks[i] = line;
            }
        }

        private void LateUpdate()
        {
            bool enraged = boss.Phase == 3 && !boss.IsDead && !boss.player.IsDead;
            if (!enraged)
            {
                if (marks != null) foreach (var line in marks) line.enabled = false;
                if (wasEnraged) art.color = Color.white;
                wasEnraged = false;
                return;
            }
            if (marks == null) CreateMarks();
            var bounds = body.bounds;
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 13f);
            float size = bounds.size.y * (.12f + pulse * .025f);
            Vector3 head = new Vector3(bounds.center.x + (art.flipX ? .25f : -.25f), bounds.max.y + .22f, transform.position.z);
            for (int i = 0; i < marks.Length; i++)
            {
                int corner = i % 4;
                float x = corner % 2 == 0 ? -1 : 1;
                float y = corner < 2 ? 1 : -1;
                var line = marks[i];
                line.enabled = true;
                line.SetPosition(0, head + new Vector3(x * .25f, y, 0) * size);
                line.SetPosition(1, head + new Vector3(x * .25f, y * .25f, 0) * size);
                line.SetPosition(2, head + new Vector3(x, y * .25f, 0) * size);
                line.startWidth = line.endWidth = i < 4 ? .14f : .075f;
                line.startColor = line.endColor = i < 4 ? new Color(.12f, .025f, .02f) : Color.Lerp(new Color(1f, .2f, .1f), new Color(1f, .65f, .3f), pulse);
            }
            art.color = new Color(1f, .72f + pulse * .28f, .65f + pulse * .35f);
            if (Time.time >= nextEmber)
            {
                nextEmber = Time.time + .35f;
                OneLastTime.Effects.ActionFeedback.Burst(bounds.center, new Color(1f, .3f, .12f, .65f), 2, .7f, true);
            }
            if (Mathf.Abs(boss.RB.velocity.x) > 2f && Time.time >= nextEcho)
            {
                nextEcho = Time.time + .14f;
                OneLastTime.Effects.ActionFeedback.Afterimage(art, new Color(1f, .2f, .12f, .3f));
            }
            wasEnraged = true;
        }

        private void OnDisable()
        {
            if (marks != null) foreach (var line in marks) line.enabled = false;
            if (art && wasEnraged) art.color = Color.white;
        }
        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}
