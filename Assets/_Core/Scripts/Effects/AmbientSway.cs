using UnityEngine;

namespace OneLastTime.Effects
{
    public class AmbientSway : MonoBehaviour
    {
        [SerializeField] private float angle = 0.8f;
        private Quaternion restingRotation;

        private void Awake()
        {
            restingRotation = transform.localRotation;
        }

        private void Update()
        {
            float sway = Mathf.Sin(Time.time * 0.9f + transform.position.x * 0.5f) * angle;
            transform.localRotation = restingRotation * Quaternion.Euler(0f, 0f, sway);
        }

        private void OnDisable()
        {
            transform.localRotation = restingRotation;
        }
    }
}
