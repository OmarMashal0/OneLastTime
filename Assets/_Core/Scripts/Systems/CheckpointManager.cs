using System.Collections;
using UnityEngine;
using OneLastTime.Player;
using OneLastTime.UI;
using OneLastTime.Enemies;
using OneLastTime.Pet;

namespace OneLastTime.Systems
{
    public class CheckpointManager : MonoBehaviour
    {
        public static CheckpointManager Instance { get; private set; }

        [Header("Fade Settings")]
        public float fadeDuration = 0.35f;

        private Checkpoint currentCheckpoint;
        private GameObject playerObj;
        private PlayerMovement playerMovement;
        private PlayerHealth playerHealth;

        private Vector3 entryPosition;
        public void SetEntryPosition(Vector3 position) => entryPosition = position;

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            FindPlayer();
            if (playerObj != null) entryPosition = playerObj.transform.position;
        }

        void FindPlayer()
        {
            playerHealth = FindObjectOfType<PlayerHealth>();
            if (playerHealth != null)
            {
                playerObj = playerHealth.gameObject;
                playerMovement = playerHealth.GetComponent<PlayerMovement>();
                return;
            }

            playerMovement = FindObjectOfType<PlayerMovement>();
            if (playerMovement != null)
            {
                playerObj = playerMovement.gameObject;
                playerHealth = playerMovement.GetComponent<PlayerHealth>() ?? playerMovement.gameObject.AddComponent<PlayerHealth>();
            }
        }

        public void SetCheckpoint(Checkpoint checkpoint)
        {
            if (checkpoint == null || checkpoint == currentCheckpoint) return;
            if (currentCheckpoint != null) currentCheckpoint.SetActivated(false);
            currentCheckpoint = checkpoint;
            currentCheckpoint.SetActivated(true);
            AudioManager.Play(Sfx.Checkpoint);
        }

        public void RespawnPlayer()
        {
            StartCoroutine(RespawnRoutine());
        }

        IEnumerator RespawnRoutine()
        {
            FindPlayer();

            // fade out screen
            var fader = ScreenFader.Instance;
            if (fader != null)
            {
                yield return fader.FadeToBlack(fadeDuration);
            }
            else
            {
                yield return new WaitForSeconds(0.2f);
            }

            // clear remaining bullets
            var bullets = FindObjectsOfType<GuardBullet>();
            foreach (var b in bullets)
            {
                if (b != null) Destroy(b.gameObject);
            }

            // reset guards to patrol positions
            var guards = FindObjectsOfType<MuseumGuard>();
            foreach (var g in guards)
            {
                if (g != null) g.ResetGuard();
            }

            // reposition player at active checkpoint
            Vector3 spawnPos = Vector3.zero;
            if (playerObj != null)
            {
                spawnPos = currentCheckpoint != null ? currentCheckpoint.SpawnPosition : entryPosition;
                playerObj.transform.position = spawnPos;

                var rb2d = playerObj.GetComponent<Rigidbody2D>();
                if (rb2d != null)
                {
                    rb2d.velocity = Vector2.zero;
                    rb2d.position = spawnPos;
                }
            }

            // revive player and restore controls
            if (playerHealth != null)
            {
                playerHealth.RestorePlayer();
            }

            // update camera limits for current area
            var cam = Camera.main;
            if (cam != null)
            {
                var camFollow = cam.GetComponent<CameraFollow>();
                if (camFollow != null)
                {
                    if (!camFollow.UseSceneLimits && spawnPos.y < -35f)
                    {
                        camFollow.SetLimits(-6.0f, 120.0f, -42.5f, -42.0f);
                    }
                    else if (!camFollow.UseSceneLimits && spawnPos.y < -15f)
                    {
                        camFollow.SetLimits(-1.0f, 151.85f, -20.65f, -20.45f);
                    }
                    else if (!camFollow.UseSceneLimits)
                    {
                        camFollow.SetLimits(0.0f, 151.85f, 0.0f, 3.0f);
                    }
                    camFollow.SnapToTarget();
                }
            }

            // move companion near player
            var raccoon = FindObjectOfType<PetFollower>();
            if (raccoon != null) raccoon.SnapToPlayer();

            // fade back in
            if (fader != null)
            {
                yield return fader.FadeFromBlack(fadeDuration);
            }
        }
    }
}
