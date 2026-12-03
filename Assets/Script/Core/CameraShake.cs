using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Screen shake for big impacts (Geb bursting out of the sand...). Shake(source, strength, duration)
// from anywhere: the closer the game camera is to the source, the stronger it shakes.
// The offset is only applied while the camera renders, then removed: the camera scripts
// (ThirdPersonCamera, lock-on) never see it and keep their own smoothing intact.
public static class CameraShake
{
    struct ShakeEvent
    {
        public Vector3 source;
        public float strength;     // metres of offset right at the source
        public float start;
        public float duration;
    }

    const float Falloff = 14f;     // no shake further than this from the source (m)
    static readonly List<ShakeEvent> shakes = new List<ShakeEvent>();
    static bool hooked;
    static Camera shaken;
    static Vector3 applied;

    // Domain reload can be off: start each play session clean
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        if (hooked)
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
        }
        hooked = false;
        shakes.Clear();
        shaken = null;
        applied = Vector3.zero;
    }

    public static void Shake(Vector3 source, float strength, float duration)
    {
        if (!hooked)
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
            hooked = true;
        }
        shakes.Add(new ShakeEvent { source = source, strength = strength, start = Time.time, duration = Mathf.Max(0.01f, duration) });
    }

    static void Begin(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType != CameraType.Game || !camera.CompareTag("MainCamera")) return;
        float amount = 0f;
        for (int i = shakes.Count - 1; i >= 0; i--)
        {
            ShakeEvent s = shakes[i];
            float t = (Time.time - s.start) / s.duration;
            if (t >= 1f || t < 0f)
            {
                shakes.RemoveAt(i);
                continue;
            }
            float near = 1f - Mathf.Clamp01(Vector3.Distance(camera.transform.position, s.source) / Falloff);
            amount = Mathf.Max(amount, s.strength * (1f - t) * (1f - t) * near);
        }
        if (amount <= 0f) return;
        float time = Time.time * 28f;
        applied = new Vector3(Mathf.PerlinNoise(time, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, time) - 0.5f, 0f) * 2f * amount;
        applied = camera.transform.rotation * applied;
        camera.transform.position += applied;
        shaken = camera;
    }

    static void End(ScriptableRenderContext context, Camera camera)
    {
        if (camera != shaken) return;
        camera.transform.position -= applied;
        shaken = null;
        applied = Vector3.zero;
    }
}
