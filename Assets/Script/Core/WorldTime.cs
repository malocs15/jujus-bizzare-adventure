using UnityEngine;

public static class WorldTime
{
    public static float Scale = 1f;
    public static float DeltaTime => Time.deltaTime * Scale;

    // Domain reload is off when entering Play mode: without this reset, leaving Play
    // during a time stop would start the next session with a frozen world.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetScale()
    {
        Scale = 1f;
    }
}
