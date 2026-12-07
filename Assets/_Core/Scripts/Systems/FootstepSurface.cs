using UnityEngine;

namespace OneLastTime.Systems
{
    public class FootstepSurface : MonoBehaviour
    {
        [SerializeField] private Sfx sound = Sfx.Footstep;
        public Sfx Sound => sound;
    }
}
