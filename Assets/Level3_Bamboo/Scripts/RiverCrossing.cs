using System.Collections.Generic;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Level3Bamboo.River
{
    // The handoff exists only between the two Level 3 scenes.
    public static class RiverProgress
    {
        public const int RequiredLogs = 5;
        private const string RiverScene = "L3_B_RiverCrossing";
        private static HashSet<string> carriedLogs;
        private static int health;
        private static int sanity;
        private static int maxHealth;
        private static int maxSanity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            carriedLogs = null;
            RiverCrossing.SeenThisRun = false;
            SceneManager.sceneLoaded -= DiscardUnclaimedCarry;
            SceneManager.sceneLoaded += DiscardUnclaimedCarry;
        }

        // A carry is only valid for the river load that follows it, so a new run
        // (or any other scene) can never pick up stale bamboo progress.
        private static void DiscardUnclaimedCarry(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && scene.name != RiverScene)
            {
                carriedLogs = null;
                RiverCrossing.SeenThisRun = false;   // a new level run: the stranger may appear again
            }
        }

        public static void Carry(IEnumerable<string> ids, BambooPlayerController player)
        {
            carriedLogs = new HashSet<string>(ids);
            health = player.Health;
            sanity = player.Sanity;
            maxHealth = player.maxHealth;
            maxSanity = player.maxSanity;
        }

        public static int Receive(BambooPlayerController player)
        {
            if (carriedLogs == null)
            {
                return 0;
            }

            int count = carriedLogs.Count;
            player.RestoreCarriedVitals(health, sanity, maxHealth, maxSanity);
            carriedLogs = null;
            return count;
        }
    }

    // The river puzzle. Ryu arrives with the logs from the bamboo trail (RiverProgress). At the log cradle he
    // presses E: if he has all 5, the logs drop into the river. Falling below the water line kills him; on
    // respawn the logs are rebuilt. Reaching the far bank saves the far checkpoint and shows "River crossed".
    public class RiverCrossing : MonoBehaviour
    {
        public BambooPlayerController player;
        public Collider2D PlayerCollider;
        [Tooltip("Ryu's Rigidbody2D and the team's PlayerMovement: used to let him jump off a log that breaks under him.")]
        public Rigidbody2D playerBody;
        public PlayerMovement movement;
        public FloatingRiverLog[] logs;
        public Transform placement;
        public Transform nearCheckpoint;
        public Transform farCheckpoint;
        public AudioSource music;
        public AudioSource sound;
        public AudioSource ambience;
        private bool audioPaused;
        public AudioClip placeClip;      // wooden thump when the logs land in place
        public AudioClip breakClip;
        public AudioClip[] splashClips;  // water splashes (clips take turns)
        public AudioClip notReadyClip;   // E at the cradle without all five logs
        private int nextClip;
        private float splashQuietUntil;  // stops two splashes playing on top of each other
        public GameObject ripplePrefab;
        public Transform effectsRoot;
        public GameObject prompt;
        public Image promptKey;
        public Sprite keyIdle;
        public Sprite keyHighlighted;
        public Sprite keyPressed;
        public TMP_Text feedback;
        public TMP_Text counter;
        [Header("Quest (same scroll as the bamboo trail)")]
        public BambooQuestScroll quest;
        public Sprite questIcon;
        public float interactionRange = 1.55f;
        public float deploymentSeconds = 0.85f;
        public float waterHeight = -0.56f;
        public float leftLip = 8.37f;
        public float rightLip = 26.19f;

        public int Collected { get; private set; }
        public bool ActiveAttempt => deployed && !complete && !player.IsDead;
        public bool Complete => complete;
        private bool deploying;
        private bool deployed;
        private bool complete;
        private bool nearSaved;
        private float messageUntil;
        private float logBrokeAt = -10f;    // when a log last broke under Ryu
        private float jumpPressedAt = -10f; // when the jump key was last pressed
        private Coroutine deployment;
        private int questStage = -1;   // 0 = place the logs, 1 = cross, 2 = crossed (-1 = nothing shown yet)

        private void Start()
        {
            WatcherStart();
            Collected = RiverProgress.Receive(player);
            counter.text = $"Logs: {Collected}/{RiverProgress.RequiredLogs}";
            player.Respawned += ResetAfterFailure;
            foreach (FloatingRiverLog log in logs)
                log.Initialize(this);
        }

        private void OnDestroy()
        {
            player.Respawned -= ResetAfterFailure;
        }

        private void Update()
        {
            WatcherUpdate();
            bool paused = Time.timeScale <= 0f;
            PauseSounds(paused);
            if (paused)
                return;

            UpdateQuest();
            float x = player.transform.position.x;
            // The river sound grows louder as Ryu walks toward the water.
            ambience.volume = 0.22f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, leftLip, x));
            CheckFallInWater(x);
            SaveCheckpoints(x);

            if (feedback.gameObject.activeSelf && Time.time >= messageUntil)
                feedback.gameObject.SetActive(false);
            UpdatePlacePrompt();
            JumpOffBrokenLog();
        }

        // A log breaks the instant Ryu lands on it, so PlayerMovement may never see it as ground and would
        // refuse the jump. This gives the same short window PlayerMovement uses on normal ground:
        // jump pressed up to jumpBufferTime before the log broke, or up to coyoteTime after it, = jump off it.
        private void JumpOffBrokenLog()
        {
            if (Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Space))
                jumpPressedAt = Time.time;

            bool logJustBroke = Time.time - logBrokeAt <= movement.coyoteTime;
            bool jumpJustPressed = Time.time - jumpPressedAt <= movement.jumpBufferTime;
            if (!logJustBroke || !jumpJustPressed || player.IsDead || player.ControlsLocked)
                return;

            playerBody.velocity = new Vector2(playerBody.velocity.x, movement.jumpVelocity);
            logBrokeAt = -10f;      // one jump per broken log
            jumpPressedAt = -10f;
        }

        // Pause and resume both river audio sources together with the game.
        private void PauseSounds(bool paused)
        {
            if (audioPaused == paused)
                return;
            audioPaused = paused;
            if (paused)
            {
                sound.Pause();
                ambience.Pause();
            }
            else
            {
                sound.UnPause();
                ambience.UnPause();
            }
        }

        // Lab 5 "deadly drop": Ryu's feet below the water line between the two banks = splash and death.
        private void CheckFallInWater(float x)
        {
            Vector3 feet = PlayerCollider.bounds.min;
            if (!player.IsDead && x > leftLip && x < rightLip && feet.y < waterHeight)
            {
                Splash(new Vector3(x, waterHeight, 0f));
                player.TriggerDeath();
            }
        }

        // Near bank: saved once when Ryu first stands there. Far bank: saved (and the crossing completed)
        // the first time he stands on it after the logs were placed.
        private void SaveCheckpoints(float x)
        {
            if (player.IsDead || !player.IsGrounded)
                return;

            if (!nearSaved && x >= nearCheckpoint.position.x && x < leftLip)
            {
                nearSaved = true;
                player.SetCheckpoint(nearCheckpoint.position);
            }

            if (deployed && !complete && x >= farCheckpoint.position.x)
            {
                complete = true;
                player.SetCheckpoint(farCheckpoint.position);
            }
        }

        // The "E" prompt at the log cradle: shown while Ryu is in range and the logs are not placed yet.
        // While the logs are being placed it stays as it is (Deploy hides it a moment later).
        private void UpdatePlacePrompt()
        {
            bool inRange = !player.IsDead && Vector2.Distance(player.transform.position, placement.position) <= interactionRange;
            if (!deploying)
                prompt.SetActive(inRange && !deployed);
            if (!inRange || deploying || deployed)
                return;

            promptKey.sprite = Mathf.Sin(Time.time * 5f) > 0.15f ? keyHighlighted : keyIdle;
            if (Input.GetKeyDown(KeyCode.E))
                TryPlace();
        }

        // Reads the real crossing state, so after a respawn or re-entry the text is still right.
        // The scroll only changes when the stage changes (not every frame).
        private void UpdateQuest()
        {
            int stage = 0;
            if (deployed)
                stage = 1;
            if (complete)
                stage = 2;
            if (quest == null || stage == questStage)
                return;

            questStage = stage;
            if (stage == 0)
                quest.Present("PLACE THE LOGS", "Place the five logs to cross the river.", questIcon);
            else if (stage == 1)
                quest.Present("CROSS THE RIVER", "Cross the river before the logs break.", questIcon);
            else
                quest.ShowDone("RIVER CROSSED", "You reached the far bank safely.", questIcon);
        }

        private void TryPlace()
        {
            if (Collected != RiverProgress.RequiredLogs)
            {
                ShowMessage("Collect all 5 logs first.", 2.4f);
                if (notReadyClip != null)
                    sound.PlayOneShot(notReadyClip, 0.35f);
                return;
            }

            deploying = true;
            promptKey.sprite = keyPressed;
            deployment = StartCoroutine(Deploy());
        }

        private IEnumerator Deploy()
        {
            yield return new WaitForSeconds(0.12f);
            prompt.SetActive(false);
            var positions = new Vector3[logs.Length];
            for (int i = 0; i < logs.Length; i++)
            {
                positions[i] = logs[i].art.localPosition;
                logs[i].gameObject.SetActive(true);
                logs[i].art.localPosition = positions[i] + Vector3.up * 0.85f;
            }
            float time = 0f;
            while (time < deploymentSeconds)
            {
                time += Time.deltaTime;
                for (int i = 0; i < logs.Length; i++)
                {
                    float fall = Mathf.Clamp01((time - i * 0.05f) / Mathf.Max(0.1f, deploymentSeconds - 0.25f));
                    logs[i].art.localPosition = positions[i] + Vector3.up * (0.85f * (1f - fall * fall));
                }
                yield return null;
            }
            for (int i = 0; i < logs.Length; i++)
            {
                logs[i].ResetLog(true);
                Splash(logs[i].transform.position, false);
            }
            // One wooden thump for the placement (not five splashes at once).
            if (placeClip != null)
                sound.PlayOneShot(placeClip, 0.7f);
            deployed = true;
            deploying = false;
            deployment = null;
        }

        private void ResetAfterFailure()
        {
            if (complete)
                return;
            if (deployment != null)
            {
                StopCoroutine(deployment);
                deployment = null;
                deployed = true;
                deploying = false;
            }
            foreach (Transform effect in effectsRoot)
                Destroy(effect.gameObject);
            sound.Stop();
            logBrokeAt = -10f;
            foreach (FloatingRiverLog log in logs)
                log.ResetLog(deployed);
        }

        // Called once by a log the moment it breaks: break sound + water splash.
        public void PlayBreak(Vector3 position)
        {
            logBrokeAt = Time.time;
            if (breakClip != null)
                sound.PlayOneShot(breakClip, 0.75f);
            Splash(position);
        }

        private void Splash(Vector3 position, bool audible = true)
        {
            position.y = waterHeight;
            if (ripplePrefab != null)
                Destroy(Instantiate(ripplePrefab, position, Quaternion.identity, effectsRoot), 0.75f);
            // A log breaking and Ryu falling in happen almost together: play only one splash.
            if (audible && Time.time >= splashQuietUntil)
            {
                AudioClip splash = Next(splashClips);
                if (splash != null)
                    sound.PlayOneShot(splash, 0.5f);
                splashQuietUntil = Time.time + 0.4f;
            }
        }

        // Picks the clips of an array in turn, so repeated splashes do not sound identical.
        private AudioClip Next(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
                return null;
            nextClip++;
            return clips[nextClip % clips.Length];
        }

        private void ShowMessage(string text, float seconds)
        {
            feedback.text = text;
            feedback.gameObject.SetActive(true);
            messageUntil = Time.time + seconds;
        }
    
        void OnDisable()
        {
            WatcherOnDisable();
        }

        // ---------- the stranger watching from across the river (once per run) ----------

        public CameraFollow2D follow;
        public Camera cam;
        public AudioSource watcherMusic;

        [Header("Stranger")]
        public SpriteRenderer watcher;
        [Tooltip("The six frames of the hooded strip: 1 standing, 2 leaning, 3-4 peeking, 5 withdrawing, 6 standing.")]
        public Sprite[] poses;
        [Tooltip("How far (world units) she leans out from behind the trunk. Negative = to the left.")]
        public float peekDistance = -0.24f;
        [Tooltip("The tree trunk already in the scene, drawn in front of her.")]
        public SpriteRenderer trunk;
        [Tooltip("Soft light behind her. Brightens briefly to light the edge of the hood.")]
        public SpriteRenderer hoodLight;
        [Tooltip("A plain black sprite that darkens everything around her.")]
        public SpriteRenderer darkness;
        [Range(0f, 1f)] public float darkAlpha = 0.9f;
        [Tooltip("While the cinematic plays, the darkness and the stranger are drawn at this sorting order and above.")]
        public int cinematicOrder = 200;

        [Header("Trigger")]
        [Tooltip("Ryu must be grounded on the far bank, past this X position.")]
        public float triggerX = 37f;

        [Header("Camera")]
        [Tooltip("Camera size while it is zoomed in on her (smaller = closer).")]
        public float zoomSize = 1.6f;
        public float blendSeconds = 1.2f;
        public float watchSeconds = 1.4f;

        // Once per level run: a static flag that RiverProgress clears when the bamboo trail loads again.
        public static bool SeenThisRun;

        private bool revealing;
        private Vector3 hiddenPosition;
        private Vector3 savedCameraPosition;
        private float savedCameraSize;
        private float savedMusicVolume;
        private int watcherOrder, trunkOrder, lightOrder;
        private Color trunkColor, lightColor;

        void WatcherStart()
        {
            hiddenPosition = watcher.transform.position;
            watcher.sprite = poses[0];
            watcherOrder = watcher.sortingOrder;
            trunkOrder = trunk.sortingOrder;
            lightOrder = hoodLight.sortingOrder;
            trunkColor = trunk.color;
            lightColor = hoodLight.color;
            darkness.enabled = false;
        }

        void WatcherUpdate()
        {
            if (revealing)
            {
                if (player.IsDead)
                    RestoreNow();   // never leave the camera or the controls locked
                return;
            }
            if (SeenThisRun || Time.timeScale <= 0f)
                return;

            // Only on the safe far bank: the river is crossed (no timed jump is running), grounded and alive.
            if (this.Complete && player.IsGrounded && !player.IsDead && player.transform.position.x >= triggerX)
            {
                SeenThisRun = true;
                StartCoroutine(Reveal());
            }
        }

        private IEnumerator Reveal()
        {
            // 1. Stop Ryu and take the camera (like the tea conversation in the bamboo trail).
            revealing = true;
            player.LockControls(true);
            follow.enabled = false;
            savedCameraPosition = cam.transform.position;
            savedCameraSize = cam.orthographicSize;
            savedMusicVolume = watcherMusic.volume;

            // Draw the darkness in front of the scenery, and her (with the light and the trunk) in front of it.
            darkness.sortingOrder = cinematicOrder;
            hoodLight.sortingOrder = cinematicOrder + 1;
            watcher.sortingOrder = cinematicOrder + 2;
            trunk.sortingOrder = cinematicOrder + 3;
            darkness.transform.position = new Vector3(hiddenPosition.x, hiddenPosition.y, 0f);
            darkness.enabled = true;

            Vector3 focus = new Vector3(hiddenPosition.x + peekDistance * 0.5f, hiddenPosition.y + 0.75f, savedCameraPosition.z);
            focus = KeepInsideLevel(focus, zoomSize);

            // 2-3. Pan and zoom in while the surroundings fade to near-black.
            for (float time = 0f; time < blendSeconds; time += Time.deltaTime)
            {
                Blend(Mathf.SmoothStep(0f, 1f, time / blendSeconds), focus);
                yield return null;
            }
            Blend(1f, focus);

            // 4-5. She peeks out; the light behind her rims the hood for a moment.
            yield return Slide(hiddenPosition, hiddenPosition + Vector3.right * peekDistance, 0.5f, poses[1]);
            watcher.sprite = poses[2];
            yield return Wait(0.35f);
            watcher.sprite = poses[3];
            yield return HoodLight(watchSeconds);

            // 5. She withdraws behind the trunk.
            watcher.sprite = poses[4];
            yield return Wait(0.3f);
            yield return Slide(hiddenPosition + Vector3.right * peekDistance, hiddenPosition, 0.5f, poses[5]);
            yield return Wait(0.3f);
            watcher.sprite = poses[0];

            // 6. Lighting and camera back, then everything else.
            for (float time = 0f; time < blendSeconds; time += Time.deltaTime)
            {
                Blend(1f - Mathf.SmoothStep(0f, 1f, time / blendSeconds), focus);
                yield return null;
            }
            RestoreNow();
        }

        // amount 0 = normal view, 1 = zoomed in and dark.
        private void Blend(float amount, Vector3 focus)
        {
            cam.transform.position = Vector3.Lerp(savedCameraPosition, focus, amount);
            cam.orthographicSize = Mathf.Lerp(savedCameraSize, zoomSize, amount);
            darkness.color = new Color(0f, 0f, 0f, darkAlpha * amount);
            trunk.color = Color.Lerp(trunkColor, new Color(0.22f, 0.22f, 0.26f, trunkColor.a), amount);
            watcherMusic.volume = Mathf.Lerp(savedMusicVolume, savedMusicVolume * 0.4f, amount);
        }

        // The light behind her brightens, holds, and fades back (only her outline catches it).
        private IEnumerator HoodLight(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                float glow = Mathf.Sin(Mathf.PI * time / seconds);
                hoodLight.color = Color.Lerp(lightColor, new Color(1f, 0.92f, 0.75f, 1f), glow);
                yield return null;
            }
            hoodLight.color = lightColor;
        }

        // Puts everything back. Called at the end, on death, and if the scene is left mid-way.
        private void RestoreNow()
        {
            if (!revealing)
                return;
            revealing = false;
            StopAllCoroutines();

            cam.transform.position = savedCameraPosition;
            cam.orthographicSize = savedCameraSize;
            watcherMusic.volume = savedMusicVolume;
            darkness.enabled = false;
            watcher.sortingOrder = watcherOrder;
            trunk.sortingOrder = trunkOrder;
            hoodLight.sortingOrder = lightOrder;
            trunk.color = trunkColor;
            hoodLight.color = lightColor;
            watcher.transform.position = hiddenPosition;
            watcher.sprite = poses[0];

            follow.enabled = true;
            player.LockControls(false);
        }

        void WatcherOnDisable()
        {
            RestoreNow();
        }

        private IEnumerator Slide(Vector3 from, Vector3 to, float seconds, Sprite pose)
        {
            watcher.sprite = pose;
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                watcher.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, time / seconds));
                yield return null;
            }
            watcher.transform.position = to;
        }

        // A wait that also freezes while the game is paused.
        private IEnumerator Wait(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime)
                yield return null;
        }

        // Keeps the zoomed camera inside the same edges CameraFollow2D uses, so no empty space shows.
        private Vector3 KeepInsideLevel(Vector3 center, float size)
        {
            float halfWidth = size * cam.aspect;
            center.x = Mathf.Clamp(center.x, follow.minWorldX + halfWidth, follow.maxWorldX - halfWidth);
            center.y = Mathf.Clamp(center.y, follow.groundBottomY + size, follow.worldTopY - size);
            return center;
        }
    }
}
