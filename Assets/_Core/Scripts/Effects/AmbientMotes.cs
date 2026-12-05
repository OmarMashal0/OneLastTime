using UnityEngine;

namespace OneLastTime.Effects
{
    public class AmbientMotes : MonoBehaviour
    {
        [SerializeField] private Sprite mote;
        [SerializeField] private Color tint = new Color(1f, 0.8f, 0.5f, 0.16f);
        [SerializeField] private float emissionRate = 4f;
        [SerializeField] private float size = 0.05f;
        [SerializeField] private bool followCamera = true;
        [SerializeField] private Vector2 area = new Vector2(1f, 2f);
        [SerializeField] private Vector2 minimumVelocity = new Vector2(-0.08f, -0.22f);
        [SerializeField] private Vector2 maximumVelocity = new Vector2(0.14f, -0.06f);
        [SerializeField] private float lifetime = 7f;

        private Camera mainCamera;
        private ParticleSystem particles;
        private Material material;

        private void Start()
        {
            mainCamera = Camera.main;
            if (mainCamera == null || mote == null) return;

            var emitter = new GameObject("AmbientParticles");
            emitter.transform.SetParent(transform, false);
            particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = tint;
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = emissionRate;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = followCamera
                ? new Vector3(mainCamera.orthographicSize * mainCamera.aspect * 2f, mainCamera.orthographicSize * 2f, 0.1f)
                : new Vector3(area.x, area.y, 0.1f);
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(minimumVelocity.x, maximumVelocity.x);
            velocity.y = new ParticleSystem.MinMaxCurve(minimumVelocity.y, maximumVelocity.y);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f),
                    new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            material = new Material(Shader.Find("Sprites/Default"));
            material.mainTexture = mote.texture;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 4;
            emitter.transform.position = followCamera
                ? new Vector3(mainCamera.transform.position.x, mainCamera.transform.position.y, 0f)
                : transform.position;
            particles.Play();
        }

        private void LateUpdate()
        {
            if (followCamera && particles != null && mainCamera != null)
                particles.transform.position = new Vector3(mainCamera.transform.position.x, mainCamera.transform.position.y, 0f);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
