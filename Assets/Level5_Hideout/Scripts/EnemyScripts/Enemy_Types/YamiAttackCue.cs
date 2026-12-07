using UnityEngine;

namespace Level5Hideout.Enemies
{
    // A small weapon glint grows during the windup; it never covers the fighters.
    public sealed class YamiAttackCue : MonoBehaviour
    {
        private Yami boss;
        private LineRenderer[] strokes;
        private Material material;
        private Color tint;
        private float age, duration;
        private int pattern;

        public static void Show(Yami boss, int pattern, float duration)
        {
            var cue = new GameObject("Yami Attack Tell").AddComponent<YamiAttackCue>();
            cue.boss = boss;
            cue.pattern = pattern;
            cue.duration = duration;
            cue.tint = pattern == 3 ? new Color(1f, .4f, .2f) :
                pattern == 5 ? new Color(.75f, .88f, 1f) : new Color(1f, .8f, .4f);
            cue.material = new Material(Shader.Find("Sprites/Default"));
            cue.strokes = new LineRenderer[2];
            var art = boss.GetComponent<SpriteRenderer>();
            for (int i = 0; i < 2; i++)
            {
                var line = new GameObject("Glint").AddComponent<LineRenderer>();
                line.transform.SetParent(cue.transform, false);
                line.sharedMaterial = cue.material;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.sortingLayerID = art.sortingLayerID;
                line.sortingOrder = art.sortingOrder + 5;
                cue.strokes[i] = line;
            }
        }

        private void LateUpdate()
        {
            if (!boss || boss.IsDead || boss.player.IsDead || boss.StateMachine.CurrentEnemyState != boss.AttackState)
            { Destroy(gameObject); return; }
            age += Time.deltaTime;
            if (age >= duration) { Destroy(gameObject); return; }
            float progress = Mathf.Clamp01(age / duration);
            var body = boss.GetComponent<Collider2D>().bounds;
            Vector3 point = body.center + Vector3.right * (boss.IsFacingRight ? 1 : -1) * (body.extents.x + .2f);
            if (pattern == 3) point.y += .75f;
            float size = Mathf.Lerp(.1f, pattern == 3 ? .65f : .38f, progress);
            Color color = tint;
            color.a = .4f + progress * .6f;
            for (int i = 0; i < strokes.Length; i++)
            {
                Vector3 axis = i == 0 ? new Vector3(.8f, 1, 0) : new Vector3(-.8f, 1, 0);
                strokes[i].SetPosition(0, point - axis * size);
                strokes[i].SetPosition(1, point + axis * size);
                strokes[i].startWidth = strokes[i].endWidth = .025f + progress * .04f;
                strokes[i].startColor = strokes[i].endColor = color;
            }
        }

        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}
