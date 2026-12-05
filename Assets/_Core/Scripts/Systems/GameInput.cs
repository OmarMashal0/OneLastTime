using UnityEngine;

namespace OneLastTime
{
    // One place for every gameplay key, so the pause menu can rebind them.
    // Bindings are saved in PlayerPrefs. Arrow keys always work for movement as well.
    public static class GameInput
    {
        public enum Action { MoveLeft, MoveRight, Jump, Sneak, Interact, Attack, AirAttack }

        public static readonly Action[] All =
            { Action.MoveLeft, Action.MoveRight, Action.Jump, Action.Sneak, Action.Interact, Action.Attack, Action.AirAttack };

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
                case Action.Attack: return KeyCode.J;
                default: return KeyCode.K;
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
                case Action.Attack: return "Attack";
                default: return "Air Attack";
            }
        }

        static string PrefKey(Action action) => "key_" + action;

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
