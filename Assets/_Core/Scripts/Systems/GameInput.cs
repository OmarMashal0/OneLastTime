using UnityEngine;

namespace OneLastTime
{
    // One place for every gameplay key, so the pause menu can rebind them.
    // Bindings are saved in PlayerPrefs. Arrow keys always work for movement as well.
    public static class GameInput
    {
        public enum Action { MoveLeft, MoveRight, Jump, Sneak, Interact, Attack, AirAttack, Dash, Parry, Heal, Skills }

        public static readonly Action[] All =
            { Action.MoveLeft, Action.MoveRight, Action.Jump, Action.Sneak, Action.Interact, Action.Attack, Action.Dash, Action.Parry, Action.Heal, Action.Skills };

        // set by the pause menu so gameplay ignores keys while it is open
        public static bool Blocked { get; set; }

        public static KeyCode Default(Action action)
        {
            switch (action)
            {
                case Action.MoveLeft: return KeyCode.A;
                case Action.MoveRight: return KeyCode.D;
                case Action.Jump: return KeyCode.Space;
                case Action.Sneak: return KeyCode.LeftShift;
                case Action.Interact: return KeyCode.E;
                case Action.Attack:
                case Action.AirAttack: return KeyCode.J;
                case Action.Dash: return KeyCode.LeftControl;
                case Action.Parry: return KeyCode.K;
                case Action.Heal: return KeyCode.H;
                case Action.Skills: return KeyCode.Tab;
                default: return KeyCode.None;
            }
        }

        public static string Label(Action action)
        {
            switch (action)
            {
                case Action.MoveLeft: return "Move Left";
                case Action.MoveRight: return "Move Right";
                case Action.Jump: return "Jump";
                case Action.Sneak: return "Sneak";
                case Action.Interact: return "Interact / Hide";
                case Action.Attack:
                case Action.AirAttack: return "Attack (ground / air)";
                case Action.Dash: return "Dash";
                case Action.Parry: return "Parry";
                case Action.Heal: return "Heal";
                case Action.Skills: return "Skills";
                default: return "Air Attack";
            }
        }

        // Keep the old AirAttack enum for compatibility, but use one attack binding everywhere.
        static string PrefKey(Action action) => "key_" + (action == Action.AirAttack ? Action.Attack : action);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void MigrateCombatBindings()
        {
            if (PlayerPrefs.GetInt("combat_bindings_jkl_v1", 0) == 1) return;
            PlayerPrefs.SetInt("key_Attack", (int)KeyCode.J);
            PlayerPrefs.SetInt("key_Parry", (int)KeyCode.K);
            PlayerPrefs.SetInt("key_Dash", (int)KeyCode.LeftControl);
            PlayerPrefs.DeleteKey("key_AirAttack");
            PlayerPrefs.SetInt("combat_bindings_jkl_v1", 1);
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void MigrateDashSneakBindings()
        {
            if (PlayerPrefs.GetInt("dash_ctrl_sneak_shift_v1", 0) == 1) return;
            PlayerPrefs.SetInt("key_Dash", (int)KeyCode.LeftControl);
            PlayerPrefs.SetInt("key_Sneak", (int)KeyCode.LeftShift);
            PlayerPrefs.SetInt("dash_ctrl_sneak_shift_v1", 1);
            PlayerPrefs.Save();
        }

        public static KeyCode Get(Action action) => (KeyCode)PlayerPrefs.GetInt(PrefKey(action), (int)Default(action));

        public static void Set(Action action, KeyCode key)
        {
            PlayerPrefs.SetInt(PrefKey(action), (int)key);
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            foreach (var a in All) PlayerPrefs.DeleteKey(PrefKey(a));
            PlayerPrefs.Save();
        }

        public static KeyCode Interact => Get(Action.Interact);

        public static bool Down(Action action) => !Blocked && Input.GetKeyDown(Get(action));
        public static bool Held(Action action) => !Blocked && Input.GetKey(Get(action));

        public static float Horizontal
        {
            get
            {
                if (Blocked) return 0f;
                float x = 0f;
                if (Input.GetKey(Get(Action.MoveRight)) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
                if (Input.GetKey(Get(Action.MoveLeft)) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
                return x;
            }
        }
    }
}
