using System.Collections.Generic;
using UnityEngine;
using OneLastTime.Effects;

namespace OneLastTime.Interaction
{
    public class MuseumWallCuts : MonoBehaviour
    {
        [SerializeField] private Sprite cutArtwork;
        [SerializeField] private SpriteRenderer[] wallPanels;
        [SerializeField] private float wallBottom = -46.3f;
        [SerializeField] private float wallTop = -39.7f;
        private readonly List<Transform> marks = new List<Transform>();

        public void Mark(Vector3 position, float width, bool flip)
        {
            if (cutArtwork == null || wallPanels == null) return;
            if (position.y < wallBottom - 0.8f || position.y > wallTop + 0.8f) return;

            // The visible wall includes narrow trim pieces between the larger panels.
            SpriteRenderer closestWall = null;
            float closestDistance = 1.15f;
            foreach (var wall in wallPanels)
            {
                if (wall == null || !wall.enabled || !wall.gameObject.activeInHierarchy) continue;
                Bounds surface = wall.bounds;
                float distance = Mathf.Abs(position.x - Mathf.Clamp(position.x, surface.min.x, surface.max.x));
                if (distance >= closestDistance) continue;
                closestDistance = distance;
                closestWall = wall;
                if (distance == 0f) break;
            }
            if (closestWall == null) return;

            position.y = Mathf.Clamp(position.y + 0.35f, wallBottom + 0.28f, wallTop - 0.28f);
            position.z = closestWall.transform.position.z;
            var feedback = closestWall.GetComponent<SurfaceFeedback>();
            if (feedback != null) feedback.PlayImpact(position, flip ? -1f : 1f);
            foreach (var existing in marks)
            {
                if (existing != null && (existing.position - position).sqrMagnitude < 0.16f) return;
            }

            var mark = new GameObject("Sword Cut in Wall");
            mark.transform.position = position;
            mark.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-40f, 40f));
            mark.transform.localScale = Vector3.one * (width / cutArtwork.bounds.size.x);
            mark.transform.SetParent(closestWall.transform, true);
            var renderer = mark.AddComponent<SpriteRenderer>();
            renderer.sprite = cutArtwork;
            renderer.sortingLayerName = "ground";
            renderer.sortingOrder = -4;
            renderer.flipX = flip;
            marks.Add(mark.transform);
        }
    }
}
