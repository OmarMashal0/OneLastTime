using UnityEngine.UI;
using TMPro;
using System.Collections;
using UnityEngine;

namespace Level3Bamboo
{
    // The Badawy boss fight in the clearing. When Ryu walks into the FightStartTrigger child, it calls
    // StartFight(): the title fades in, and every few seconds Badawy summons a pair of Gloom Eyes
    // (Purple and Green Eye prefabs). The trail gate stays closed until Badawy is defeated.
    // If Ryu dies first, the fight resets.
    public class BadawyEncounter : MonoBehaviour
    {
        public BambooPlayerController player;
        [Tooltip("Trigger at the clearing entrance; the fight starts when Ryu walks in.")]
        public PlayerTriggerZone startZone;
        public Collider2D playerCollider;
        public ForestEnemy badawy;
        public ForestEnemy purpleEye;
        public ForestEnemy greenEye;
        public GameObject trailBlocker;
        [Header("Sound")]
        public AudioSource sound;
        public AudioClip gateOpenClip;
        public event System.Action ObjectiveChanged;
        public CanvasGroup encounterTitle;
        public float spawnInterval = 6f;

        public bool Active { get; private set; }
        public bool Completed { get; private set; }
        public int LivingEyes { get; private set; }
        private readonly System.Collections.Generic.List<ForestEnemy> eyes = new System.Collections.Generic.List<ForestEnemy>();
        private Vector3 bossHome;
        private float nextPair;
        private float titleTime;
        private int pairs;
        public float summonWarning = 0.45f;
        private bool warned;
        private readonly Collider2D[] spawnObstructions = new Collider2D[1];

        // Start is called before the first frame update
        void Start()
        {
            HallucStart();
            bossHome = badawy.transform.position;
            badawy.ResetEnemy(bossHome);
            badawy.CanBeHit = false;
            encounterTitle.alpha = 0f;
            player.Respawned += ResetUnfinishedFight;
            badawy.Defeated += OnBadawyDefeated;
        }

        void OnDestroy()
        {
            if (player != null)
                player.Respawned -= ResetUnfinishedFight;
            if (badawy != null)
                badawy.Defeated -= OnBadawyDefeated;
        }

        // Called by FightStartTrigger when Ryu walks into the clearing.
        public void StartFight()
        {
            if (Active || Completed || player.IsDead || Time.timeScale <= 0f)
                return;

            Active = true;
            badawy.CanBeHit = true;
            titleTime = 0f;
            encounterTitle.alpha = 0f;
            nextPair = Time.time + summonWarning;
            warned = false;
            ObjectiveChanged?.Invoke();
        }

        // Update is called once per frame
        void Update()
        {
            HallucUpdate();
            if (startZone != null && startZone.PlayerInside && !Active)
                StartFight();
            if (Time.timeScale <= 0f || Completed || player.IsDead)
                return;

            if (!Active)
                return;

            titleTime += Time.deltaTime;
            encounterTitle.alpha = Mathf.Min(Mathf.Clamp01(titleTime / 0.62f), Mathf.Clamp01((3f - titleTime) / 0.8f));
            if (badawy.Alive && !warned && Time.time >= nextPair - summonWarning)
            {
                warned = true;
                badawy.WarnSummon(summonWarning);
            }
            if (badawy.Alive && Time.time >= nextPair)
            {
                SpawnPair();
                warned = false;
                nextPair += Mathf.Max(0.1f, spawnInterval);
            }
        }

        private void SpawnPair()
        {
            badawy.Summon();
            Spawn(purpleEye, -1f);
            Spawn(greenEye, 1f);
            pairs++;
        }

        private void Spawn(ForestEnemy prefab, float side)
        {
            Vector3 position = bossHome + new Vector3(side * 2.35f, 1.36f + (pairs % 3) * 0.34f, 0f);
            var filter = new ContactFilter2D { useTriggers = false };
            for (int i = 0; i < 8; i++)
            {
                var nearby = Physics2D.OverlapCircle(position, 0.44f, filter, spawnObstructions);
                if (nearby == 0)
                    break;
                position.y += 0.52f;
            }

            ForestEnemy eye = Instantiate(prefab, position, Quaternion.identity, transform);
            eye.player = player;
            eye.playerCollider = playerCollider;
            eye.MinimumFlightY = bossHome.y + 0.65f;
            eye.Defeated += OnEyeDefeated;
            eye.ResetEnemy(position);
            eyes.RemoveAll(item => item == null);
            eyes.Add(eye);
            LivingEyes++;
        }

        private void OnEyeDefeated(ForestEnemy eye)
        {
            eye.Defeated -= OnEyeDefeated;
            LivingEyes--;
            TryComplete();
        }

        private void OnBadawyDefeated(ForestEnemy enemy)
        {
            if (LivingEyes > 0)
                ObjectiveChanged?.Invoke();
            TryComplete();
        }

        private void TryComplete()
        {
            if (!Active || badawy.Alive || LivingEyes != 0)
                return;

            Active = false;
            Completed = true;
            encounterTitle.alpha = 0f;
            trailBlocker.SetActive(false);
            if (sound != null && gateOpenClip != null)
                sound.PlayOneShot(gateOpenClip, 0.7f);   // the trail gate opens
            ObjectiveChanged?.Invoke();
        }

        private void ResetUnfinishedFight()
        {
            if (Completed)
                return;

            foreach (ForestEnemy eye in eyes)
            {
                if (eye == null)
                    continue;
                eye.Defeated -= OnEyeDefeated;
                eye.gameObject.SetActive(false);
                Destroy(eye.gameObject);
            }
            eyes.Clear();
            LivingEyes = 0;
            pairs = 0;
            Active = false;
            nextPair = 0f;
            badawy.ResetEnemy(bossHome);
            badawy.CanBeHit = false;
            encounterTitle.alpha = 0f;
            ObjectiveChanged?.Invoke();
        }
    
        void OnEnable()
        {
            HallucOnEnable();
        }

        void OnDisable()
        {
            HallucOnDisable();
        }

        // ---------- the hallucination after the fight ----------

        // References from Unity Inspector
        public LogCollection logs;

        [Header("Voice and music")]
        public AudioSource voice;
        public AudioClip voiceClip;
        public AudioSource music;
        [Range(0f, 1f)] public float musicVolumeDuringVoice = 0.25f;
        [Tooltip("Optional low drone under the voice.")]
        public AudioSource drone;
        [Range(0f, 1f)] public float droneVolume = 0.35f;

        [Header("Camera")]
        public Camera cam;
        public CameraFollow2D follow;
        public float zoomSize = 3.1f;
        public Vector2 focusOffset = new Vector2(0f, 0.9f);
        [Tooltip("Strength of the first shake (world units).")]
        public float shakeStrength = 0.16f;
        public float shakeSeconds = 1.3f;
        [Tooltip("Small tremor that stays while the voice plays.")]
        public float tremorStrength = 0.025f;
        [Tooltip("Slow camera tilt in degrees.")]
        public float tiltDegrees = 1.5f;

        [Header("Screen")]
        public Image darkOverlay;
        [Range(0f, 1f)] public float overlayAlpha = 0.42f;
        [Range(0f, 0.3f)] public float pulseAmount = 0.08f;

        [Header("Subtitle")]
        [Tooltip("English subtitle shown while the Japanese voice plays.")]
        public TMP_Text subtitle;
        public string subtitleText = "Dad… where are you?";

        [Header("Timing (seconds)")]
        public float fadeInSeconds = 1.2f;
        public float holdAfterVoice = 0.2f;
        public float fadeOutSeconds = 1.4f;

        [Header("Sanity")]
        public int sanityAfterEvent = 80;

        // Internal variables
        private bool played;
        private bool running;
        private bool controlsLocked;
        private bool cameraTaken;
        private bool audioPaused;

        private Vector3 savedCameraPosition;
        private Quaternion savedCameraRotation;
        private float savedCameraSize;
        private float savedMusicVolume;
        private Vector3 focusPosition;

        private void HallucStart()
        {
            SetOverlay(0f);
            SetSubtitle(0f);
        }

        private void HallucOnEnable()
        {
            this.ObjectiveChanged += OnBadawyChanged;
        }

        private void HallucOnDisable()
        {
            this.ObjectiveChanged -= OnBadawyChanged;
            RestoreNow();
        }

        private void HallucUpdate()
        {
            if (!running) return;

            // Pause or resume audio with the game
            bool paused = Time.timeScale <= 0f;

            if (!paused && !player.IsDead && Input.GetKeyDown(KeyCode.Space))
            {
                player.SetSanity(sanityAfterEvent);
                RestoreNow();
                return;
            }

            if (paused != audioPaused)
            {
                audioPaused = paused;

                if (paused)
                {
                    voice.Pause();
                    if (drone != null) drone.Pause();
                }
                else
                {
                    voice.UnPause();
                    if (drone != null) drone.UnPause();
                }
            }

            if (player.IsDead)
                RestoreNow();
        }

        // The Badawy fight reports every change; the first time it is completed, the hallucination starts.
        // "played" stays true after a checkpoint respawn, so it never plays twice in one run.
        private void OnBadawyChanged()
        {
            if (played || !this.Completed) return;

            played = true;
            StartCoroutine(PlaySequence());
        }

        // Main hallucination sequence
        private IEnumerator PlaySequence()
        {
            // 1. Wait until Badawy's death animation is over (he switches himself off)
            //    and Ryu is alive, on the ground and not picking up a log
            while (this.badawy.gameObject.activeSelf ||
                   logs.BusyWithLog ||
                   player.IsDead ||
                   !player.IsGrounded)
            {
                yield return null;
            }

            running = true;
            player.LockControls(true);
            controlsLocked = true;

            // Wait for Ryu to stop moving
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            float wait = 0f;

            while (wait < 1f && Mathf.Abs(body.velocity.x) > 0.05f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            // 2. Prepare camera and sounds
            SaveCameraAndMusic();
            StartSounds();

            // 3. Fade in hallucination
            float elapsed = 0f;
            bool sanityChanged = false;

            while (elapsed < fadeInSeconds)
            {
                elapsed += Time.deltaTime;

                float amount = Mathf.SmoothStep(
                    0f, 1f, elapsed / fadeInSeconds);

                SetCamera(amount, elapsed, true);
                SetOverlay(OverlayAt(elapsed) * amount);
                SetAudio(amount);
                SetSubtitle(Mathf.Clamp01(elapsed / 0.4f));

                // Change sanity once
                if (!sanityChanged && amount >= 0.5f)
                {
                    player.SetSanity(sanityAfterEvent);
                    sanityChanged = true;
                }

                yield return null;
            }

            if (!sanityChanged)
                player.SetSanity(sanityAfterEvent);

            // 4. Wait until the voice finishes
            float remaining =
                Mathf.Max(0f, voiceClip.length - elapsed)
                + holdAfterVoice;

            while (remaining > 0f)
            {
                remaining -= Time.deltaTime;
                elapsed += Time.deltaTime;

                cam.transform.position =
                    focusPosition + Shake(elapsed);

                cam.transform.rotation =
                    savedCameraRotation *
                    Quaternion.Euler(0f, 0f, Tilt(elapsed));

                SetOverlay(OverlayAt(elapsed));
                SetSubtitle(1f);

                yield return null;
            }

            // 5. Fade out hallucination
            float fade = 0f;

            while (fade < fadeOutSeconds)
            {
                fade += Time.deltaTime;
                elapsed += Time.deltaTime;

                float amount = Mathf.SmoothStep(
                    0f, 1f, fade / fadeOutSeconds);

                SetCamera(amount, elapsed, false);
                SetOverlay(OverlayAt(elapsed) * (1f - amount));
                SetAudio(1f - amount);

                SetSubtitle(
                    1f - Mathf.Clamp01(fade / 0.5f));

                yield return null;
            }

            // 6. Return everything to normal
            RestoreNow();
        }

        // Save the normal camera and music settings
        private void SaveCameraAndMusic()
        {
            savedCameraPosition = cam.transform.position;
            savedCameraRotation = cam.transform.rotation;
            savedCameraSize = cam.orthographicSize;
            savedMusicVolume = music.volume;

            follow.enabled = false;
            cameraTaken = true;

            focusPosition = new Vector3(
                player.transform.position.x + focusOffset.x,
                player.transform.position.y + focusOffset.y,
                savedCameraPosition.z);

            focusPosition = KeepInsideLevel(focusPosition);
        }

        // Play the voice and background drone
        private void StartSounds()
        {
            if (subtitle != null)
                subtitle.text = subtitleText;

            voice.clip = voiceClip;
            voice.loop = false;
            voice.Play();

            if (drone != null)
            {
                drone.volume = 0f;
                drone.Play();
            }
        }

        // Move and zoom the camera smoothly
        private void SetCamera(
            float amount, float time, bool fadingIn)
        {
            if (fadingIn)
            {
                cam.transform.position =
                    Vector3.Lerp(
                        savedCameraPosition,
                        focusPosition,
                        amount)
                    + Shake(time) * amount;

                cam.transform.rotation =
                    savedCameraRotation *
                    Quaternion.Euler(
                        0f, 0f, Tilt(time) * amount);

                cam.orthographicSize =
                    Mathf.Lerp(
                        savedCameraSize,
                        zoomSize,
                        amount);
            }
            else
            {
                cam.transform.position =
                    Vector3.Lerp(
                        focusPosition,
                        savedCameraPosition,
                        amount);

                cam.transform.rotation =
                    savedCameraRotation *
                    Quaternion.Euler(
                        0f, 0f,
                        Tilt(time) * (1f - amount));

                cam.orthographicSize =
                    Mathf.Lerp(
                        zoomSize,
                        savedCameraSize,
                        amount);
            }
        }

        // Prevent the camera from showing outside the level
        private Vector3 KeepInsideLevel(Vector3 center)
        {
            float halfHeight = zoomSize;
            float halfWidth = zoomSize * cam.aspect;

            float margin =
                halfWidth * Mathf.Sin(
                    tiltDegrees * Mathf.Deg2Rad)
                + shakeStrength;

            center.y = Mathf.Clamp(
                center.y,
                follow.groundBottomY + halfHeight + margin,
                follow.worldTopY - halfHeight - margin);

            center.x = Mathf.Clamp(
                center.x,
                follow.minWorldX + halfWidth + margin,
                follow.maxWorldX - halfWidth - margin);

            return center;
        }

        // Camera shaking effect
        private Vector3 Shake(float time)
        {
            float strength = tremorStrength;

            if (time < shakeSeconds)
            {
                strength = Mathf.Lerp(
                    shakeStrength,
                    tremorStrength,
                    time / shakeSeconds);
            }

            float x =
                (Mathf.PerlinNoise(time * 16f, 0.3f) - 0.5f) * 2f;

            float y =
                (Mathf.PerlinNoise(0.7f, time * 16f) - 0.5f) * 2f;

            return new Vector3(x, y, 0f) * strength;
        }

        // Slowly tilt the camera
        private float Tilt(float time)
        {
            return Mathf.Sin(time * 1.3f) * tiltDegrees;
        }

        // Make the darkness pulse like a heartbeat
        private float OverlayAt(float time)
        {
            float beat = Mathf.Pow(
                Mathf.Abs(Mathf.Sin(time * 2.6f)), 6f);

            return overlayAlpha + pulseAmount * beat;
        }

        // Fade music down and drone up
        private void SetAudio(float amount)
        {
            music.volume = Mathf.Lerp(
                savedMusicVolume,
                savedMusicVolume * musicVolumeDuringVoice,
                amount);

            if (drone != null)
                drone.volume = droneVolume * amount;
        }

        // Change subtitle visibility
        private void SetSubtitle(float alpha)
        {
            if (subtitle != null)
                subtitle.alpha = alpha;
        }

        // Change dark overlay visibility
        private void SetOverlay(float alpha)
        {
            if (darkOverlay == null) return;

            Color color = darkOverlay.color;
            color.a = alpha;
            darkOverlay.color = color;
        }

        // Restore the game after hallucination
        private void RestoreNow()
        {
            if (!running) return;

            running = false;
            StopAllCoroutines();

            if (voice != null) voice.Stop();
            if (drone != null) drone.Stop();

            if (cameraTaken)
            {
                if (cam != null)
                {
                    cam.transform.position = savedCameraPosition;
                    cam.transform.rotation = savedCameraRotation;
                    cam.orthographicSize = savedCameraSize;
                }

                if (music != null)
                    music.volume = savedMusicVolume;

                if (follow != null)
                    follow.enabled = true;

                cameraTaken = false;
            }

            SetOverlay(0f);
            SetSubtitle(0f);

            if (controlsLocked && player != null)
                player.LockControls(false);

            controlsLocked = false;
        }
    }
}
