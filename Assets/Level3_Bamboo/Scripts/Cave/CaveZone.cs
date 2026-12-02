using UnityEngine;

namespace Level3Bamboo
{
    // A trigger that covers the whole cave (and the hole above it). It also owns the cave "reset".
    // While Ryu is inside: Shift walks a little slower, the camera may follow him below the forest
    // floor, and the cave instruction shows. His respawn point is the Retry Point ABOVE the cave,
    // just before the cracked ground.
    // The cave resets (bear asleep at home, torch back on its bracket, cracked ground whole again,
    // introduction ready) when Ryu dies, and when he climbs out of the escape shaft.
    // The cave holds two logs behind the bear family. Each one is "pending" from the moment Ryu picks it up
    // until he climbs out of the shaft. If he dies, every pending cave log goes back to its spot and the
    // counter drops by one for each of them (only for those). Logs he already carried out stay collected.
    // Every other log is left alone.
    // (The team's PlayerMovement already walks slowly with Left Shift everywhere; the cave only lowers that speed.)
    public class CaveZone : MonoBehaviour
    {
        public BambooPlayerController player;
        public PlayerMovement movement;
        public CameraFollow2D cameraFollow;
        [Tooltip("The cave's logs. The instruction hides once all of them have been collected.")]
        public CollectibleLog[] logs;
        public LogCollection logCollection;
        public GameObject instruction;
        [Tooltip("Ryu's feet are placed here when he dies in the cave (above ground, before the cracked ground).")]
        public Transform retryPoint;
        [Tooltip("Ryu's feet are placed here if he dies after climbing out.")]
        public Transform surfaceReturn;
        [Tooltip("Forest foreground plants that would float inside the cave view. Hidden while Ryu is underground.")]
        public GameObject[] surfaceForeground;

        [Header("Reset for another try")]
        public SleepingBear bear;
        public TorchPickup torch;
        public CrackedGround crackedGround;
        public BearIntroduction introduction;
        public WallClimbShaft escapeShaft;

        public float caveSneakSpeed = 2.2f;
        [Tooltip("The lowest point the camera may show while Ryu is in the cave.")]
        public float caveCameraBottom = -14.2f;
        [Tooltip("How fast (units per second) the camera's floor limit moves down or back up.")]
        public float cameraLimitSpeed = 9f;

        public bool PlayerInside { get; private set; }

        private bool[] pending;     // per cave log: collected, but Ryu has not reached the surface with it yet
        private bool[] carriedOut;  // per cave log: he reached the surface with it, never return it again
        private float normalSneakSpeed;
        private float normalCameraBottom;

        void Start()
        {
            pending = new bool[logs.Length];
            carriedOut = new bool[logs.Length];
            normalSneakSpeed = movement.sneakSpeed;
            normalCameraBottom = cameraFollow.groundBottomY;
            instruction.SetActive(false);
            player.Respawned += OnRespawned;
        }

        void OnDestroy()
        {
            if (player != null)
                player.Respawned -= OnRespawned;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.tag != "Player" || PlayerInside || player.IsDead)
                return;
            PlayerInside = true;
            player.SetCheckpoint(retryPoint.position);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (other.tag != "Player" || !PlayerInside || player.IsDead)
                return;
            PlayerInside = false;
            // Climbed out of the shaft: later deaths respawn on the far side, and the cave is reset.
            if (escapeShaft.PlayerInside)
            {
                player.SetCheckpoint(surfaceReturn.position);
                for (int i = 0; i < logs.Length; i++)
                {
                    if (pending[i])
                        carriedOut[i] = true;   // safe on the surface: kept for the rest of the run
                    pending[i] = false;
                }
            }
            ResetCave();
        }

        // Ryu respawned (he is now above the cave): reset the cave, put the forest settings back at once,
        // and snap the camera onto Ryu.
        private void OnRespawned()
        {
            PlayerInside = false;
            for (int i = 0; i < logs.Length; i++)
            {
                if (pending[i])
                    logCollection.Uncollect(logs[i]);   // back to its spot, counter -1 (only once per log)
                pending[i] = false;
            }
            ResetCave();
            movement.sneakSpeed = normalSneakSpeed;
            cameraFollow.groundBottomY = normalCameraBottom;
            cameraFollow.Target = player.transform;
            cameraFollow.ResetPositionImmediate();
        }

        // The one reset for another try (the cave logs are handled in OnRespawned).
        public void ResetCave()
        {
            introduction.ResetIntro();
            bear.ResetBear();
            torch.ResetTorch();
            crackedGround.ResetGround();
        }

        void Update()
        {
            movement.sneakSpeed = PlayerInside ? caveSneakSpeed : normalSneakSpeed;

            float bottom = PlayerInside ? caveCameraBottom : normalCameraBottom;
            cameraFollow.groundBottomY = Mathf.MoveTowards(cameraFollow.groundBottomY, bottom, cameraLimitSpeed * Time.deltaTime);

            // Picked up in the cave (and not yet carried out): remember it, so a death can return it.
            bool anyLogLeft = false;
            for (int i = 0; i < logs.Length; i++)
            {
                bool collected = !logs[i].gameObject.activeSelf;
                if (PlayerInside && collected && !player.IsDead && !carriedOut[i])
                    pending[i] = true;
                if (!collected)
                    anyLogLeft = true;
            }

            instruction.SetActive(PlayerInside && anyLogLeft && Time.timeScale > 0f);
            foreach (GameObject plant in surfaceForeground)
                plant.SetActive(!PlayerInside);
        }
    }
}
