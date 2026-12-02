using UnityEngine;

// Plays one of a few clips when the object appears (S3-M2): put on one-shot effects
// such as the ice shards, so the same break does not sound twice the same.
public class RandomSound : MonoBehaviour
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 0.6f;
    public Vector2 pitchRange = new Vector2(0.9f, 1.15f);
    [Range(0f, 1f)] public float spatial = 0.8f;   // 0 = heard the same everywhere, 1 = fully 3D

    void Start()
    {
        if (clips == null || clips.Length == 0) return;
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial;
        source.minDistance = 3f;
        source.maxDistance = 40f;
        source.pitch = Random.Range(pitchRange.x, pitchRange.y);
        float master = AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 1f;
        source.PlayOneShot(clips[Random.Range(0, clips.Length)], volume * master);
    }
}
