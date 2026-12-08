using UnityEngine;

// Cutscene copies of Ryu reuse his gameplay animations, which fire events meant for PlayerHealth.
// This catches them so Unity doesn't warn "AnimationEvent has no receiver".
public class CutsceneAnimationEventSink : MonoBehaviour
{
    public void OnDeathAnimationComplete() { }
}
