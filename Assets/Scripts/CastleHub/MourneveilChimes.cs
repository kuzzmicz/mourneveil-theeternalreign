using System;
using System.Collections;
using UnityEngine;

// A tiny music box shared by the park and the hall. All timing also has a visual cue.
[DisallowMultipleComponent]
public sealed class MourneveilChimes : MonoBehaviour
{
    private AudioSource speaker;
    private readonly AudioClip[] clips = new AudioClip[4];
    private bool silent;
    public bool Playing { get; private set; }

    private void Awake()
    {
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0f;
        speaker.volume = 0.38f;
    }

    private static AudioClip MakeBell(int key)
    {
        const int rate = 24000;
        float[] samples = new float[rate];
        float frequency = key == 0 ? 293.665f : key == 1 ? 349.228f : key == 2 ? 440f : 587.33f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            float phase = 2f * Mathf.PI * frequency * t;
            float envelope = Mathf.Min(1f, Mathf.Min(160f*t, 24f*(1f-t))) * Mathf.Exp(-4.3f*t);
            samples[i] = envelope * (0.56f*Mathf.Sin(phase) +
                0.17f*Mathf.Sin(2.003f*phase) + 0.09f*Mathf.Sin(4.09f*phase)*Mathf.Exp(-11f*t));
        }
        AudioClip bell = AudioClip.Create("Ashen Hall " + key, rate, 1, rate, false);
        if (bell != null) bell.SetData(samples, 0);
        return bell;
    }

    public void Strike(int key)
    {
        if (silent || key < 0 || key >= clips.Length || speaker == null) return;
        try
        {
            if (clips[key] == null) clips[key] = MakeBell(key);
            if (clips[key] != null) speaker.PlayOneShot(clips[key]);
        }
        catch (Exception e)
        {
            silent = true;
            Debug.LogWarning("[Mourneveil] Continuing with visual notes. " + e.Message);
        }
    }

    public void Demonstrate(Action<int> highlight)
    {
        if (!Playing && isActiveAndEnabled) StartCoroutine(Sequence(highlight));
    }

    private IEnumerator Sequence(Action<int> highlight)
    {
        Playing = true;
        yield return new WaitForSecondsRealtime(0.28f);
        for (int i = 0; i < 3; i++)
        {
            int key = AshenHallRules.Note(i);
            Strike(key);
            if (highlight != null) highlight(key);
            yield return new WaitForSecondsRealtime(0.47f);
            if (highlight != null) highlight(-1);
            yield return new WaitForSecondsRealtime(0.16f);
        }
        Playing = false;
        if (highlight != null) highlight(-1);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        Playing = false;
        if (speaker != null) speaker.Stop();
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in clips) if (clip != null) Destroy(clip);
    }
}
