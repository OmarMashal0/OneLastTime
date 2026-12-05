using System;
using UnityEngine;

namespace Level3Bamboo
{
    // Chooses what the quest scroll says. Each log site has a quest area (a trigger). When Ryu walks into
    // one whose log is still waiting, the scroll shows that site's instructions. It also reacts to the
    // Badawy fight and to collected logs.
    public class BambooQuestDirector : MonoBehaviour
    {
        [Serializable]
        public class Section
        {
            [Tooltip("The quest area trigger (child of QuestDirector).")]
            public PlayerTriggerZone area;
            public CollectibleLog log;
            public Sprite icon;
            public string title;
            [TextArea] public string instruction;
            [Tooltip("On: the log starts locked by a puzzle; once unlocked the scroll says 'COLLECT THE LOG'.")]
            public bool requiresUnlock;
            [NonSerialized] public bool inside;
        }

        public BambooPlayerController player;
        public LogCollection collection;
        public BadawyEncounter badawy;
        public BambooQuestScroll scroll;
        public Section[] sections;
        public Sprite logIcon;
        public Sprite swordIcon;

        private Section active;
        private bool showingCollect;   // the scroll shows "COLLECT THE LOG" for the active section
        private bool trackingBoss;
        private bool bossBriefShown;

        // Start is called before the first frame update
        void Start()
        {
            player.Respawned += RestoreObjective;
            collection.LogCollected += HandleCollection;
            badawy.ObjectiveChanged += HandleBoss;
        }

        void OnDestroy()
        {
            if (player != null) player.Respawned -= RestoreObjective;
            if (collection != null) collection.LogCollected -= HandleCollection;
            if (badawy != null) badawy.ObjectiveChanged -= HandleBoss;
        }

        // Update is called once per frame
        void Update()
        {
            if (player.IsDead || badawy.Active)
                return;

            foreach (Section section in sections)
            {
                bool inside = section.area.PlayerInside;
                if (inside && !section.inside && section.log.gameObject.activeSelf && section != active)
                {
                    active = section;
                    ShowSection();
                }
                section.inside = inside;
            }

            // A puzzle was just solved: switch the scroll to "COLLECT THE LOG".
            if (active != null && Unlocked(active) != showingCollect)
                ShowSection();
        }

        private static bool Unlocked(Section section)
        {
            return section.requiresUnlock && !section.log.locked;
        }

        private void ShowSection()
        {
            showingCollect = Unlocked(active);
            if (showingCollect)
                scroll.RestoreReminder("COLLECT THE LOG", "Approach the log and press E.", logIcon);
            else
                scroll.RestoreReminder(active.title, active.instruction, active.icon);
        }

        private void HandleBoss()
        {
            if (badawy.Active)
            {
                trackingBoss = true;
                active = null;
                if (!badawy.badawy.Alive)
                    scroll.RestoreReminder("Defeat the remaining Gloom Eyes.", "", swordIcon);
                else if (!bossBriefShown)
                {
                    bossBriefShown = true;
                    scroll.Present("CLEAR THE TRAIL", "Defeat Badawy and his Gloom Eyes to open the way forward.", swordIcon);
                }
                else
                    scroll.RestoreReminder("CLEAR THE TRAIL", "Defeat Badawy and his Gloom Eyes.", swordIcon);
            }
            else if (trackingBoss)
            {
                trackingBoss = false;
                if (badawy.Completed)
                    scroll.Hide();
                else
                    scroll.RestoreReminder("CLEAR THE TRAIL", "Return to the clearing to retry.", swordIcon);
            }
        }

        private void HandleCollection(CollectibleLog log, int count, int total)
        {
            active = null;
            if (count == total)
                scroll.Complete(logIcon);
            else
                scroll.Hide();
        }

        private void RestoreObjective()
        {
            if (badawy.Active)
                HandleBoss();
            else if (active != null && active.log.gameObject.activeSelf)
                ShowSection();
            else if (bossBriefShown && !badawy.Completed)
                scroll.RestoreReminder("CLEAR THE TRAIL", "Return to the clearing to retry.", swordIcon);
            else
                scroll.Hide();
        }
    }
}
