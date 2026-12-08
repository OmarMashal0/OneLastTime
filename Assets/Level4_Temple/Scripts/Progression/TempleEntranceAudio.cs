using OneLastTime.Systems;
using UnityEngine;

public class TempleEntranceAudio : MonoBehaviour
{
    [SerializeField] Transform ryu;
    [SerializeField] AudioClip outsideAmbience, insideAmbience, templeAmbienceLayer;
    [SerializeField] AudioClip outsideMusicLayer, insideMusicLayer;
    [SerializeField] AudioClip outsideMusic, insideMusic;

    bool initialized, indoors;

    void LateUpdate()
    {
        AudioManager audio = AudioManager.Instance;
        if (!ryu || !audio)
            return;

        float distance = ryu.position.x - transform.position.x;
        // A small gap on the way out avoids flapping while standing at the threshold.
        bool inside = distance > (indoors ? -0.15f : 0f);
        if (initialized && inside == indoors)
            return;

        initialized = true;
        indoors = inside;
        audio.PlayAmbience(inside ? insideAmbience : outsideAmbience);
        audio.PlayAmbienceLayer(inside ? templeAmbienceLayer : null);
        audio.PlayMusic(inside ? insideMusic : outsideMusic);
        audio.PlayMusicLayer(inside ? insideMusicLayer : outsideMusicLayer);
    }
}
