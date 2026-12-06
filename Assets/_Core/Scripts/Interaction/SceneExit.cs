using System.Collections;
using UnityEngine;
using UnityEngine.Playables;

namespace OneLastTime.Interaction
{
    public sealed class SceneExit : MonoBehaviour
    {
        [SerializeField] private string nextScene;
        [SerializeField] private float delay;
        [SerializeField] private bool playOnStart;
        [SerializeField] private bool requireVillageNote;
        [SerializeField] private Level3Bamboo.River.RiverCrossing crossing;
        [SerializeField] private PlayableDirector timeline;
        private bool leaving;

        private void Start() { if (playOnStart) Leave(); }
        private void OnEnable() { if (timeline != null) timeline.stopped += TimelineFinished; }
        private void OnDisable() { if (timeline != null) timeline.stopped -= TimelineFinished; }
        private void TimelineFinished(PlayableDirector director)
        {
            if (Application.isPlaying && gameObject.scene.isLoaded) Leave();
        }
        private void Update()
        {
            // Hold-mode timelines pause at their last frame instead of firing stopped.
            if (timeline != null && timeline.duration > 0 && timeline.time >= timeline.duration - 0.05)
                Leave();
        }
        private void OnTriggerStay2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerMovement>();
            if (player == null || !player.isActiveAndEnabled || !player.canMove || GameInput.Blocked || Time.timeScale <= 0) return;
            var health = player.GetComponent<OneLastTime.Player.PlayerHealth>();
            if (health != null && health.IsDead) return;
            if (requireVillageNote && !NoticeboardRunes.ScrollHotbar.NoteIdentified) return;
            if (crossing != null && (!crossing.Complete || !Level3Bamboo.River.RiverWatcherReveal.SeenThisRun)) return;
            Leave();
        }
        public void Leave()
        {
            if (leaving) return;
            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogError("Scene exit destination is missing from Build Settings: " + nextScene, this);
                return;
            }
            leaving = true;
            StartCoroutine(Depart());
        }
        private IEnumerator Depart()
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            SceneFader.Ensure().FadeToScene(nextScene);
        }
    }
}
