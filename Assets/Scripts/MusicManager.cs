using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class MusicManager : MonoBehaviour
{
    public AudioClip[] tracks; // 2 müzik ekle: 0 bitince 1, 1 bitince 0 döner

    static MusicManager instance;
    AudioSource source;
    int currentIndex = -1;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        source = GetComponent<AudioSource>();
        source.loop = false;
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        if (tracks != null && tracks.Length > 0)
            PlayTrack(0);
    }

    void Update()
    {
        if (tracks == null || tracks.Length == 0 || source == null) return;
        if (!source.isPlaying)
            PlayTrack((currentIndex + 1) % tracks.Length);
    }

    void PlayTrack(int index)
    {
        if (index < 0 || index >= tracks.Length) return;
        AudioClip clip = tracks[index];
        if (!clip) return;

        currentIndex = index;
        source.clip = clip;
        source.Play();
    }
}