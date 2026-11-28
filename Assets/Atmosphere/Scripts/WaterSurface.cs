using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The water of the scene: an endless surface at the height of this object, plus everything seen under and above it.
/// Rendered by <see cref="AtmosphereRendererFeature"/>, no mesh needed.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class WaterSurface : MonoBehaviour
{
    [Header("Waves")]
    [Min(0)] public float waveHeight = 0.1f;
    [Min(0.1f)] public float waveLength = 5f;
    public float waveSpeed = 1.4f;
    [Range(0, 1), Tooltip("Small ripples. Only changes shading, not the shape.")] public float rippleStrength = 0.12f;
    [Min(0.01f)] public float rippleScale = 1.1f;

    [Header("Underwater fog")]
    public Color shallowColor = new Color(0.04f, 0.38f, 0.54f);
    public Color deepColor = new Color(0.015f, 0.10f, 0.22f);
    [Min(0.1f), Tooltip("Metres below the surface at which the water reaches the deep color.")] public float colorDepth = 14f;
    [Min(0)] public float fogDensity = 0.006f;
    [Min(0), Tooltip("Distance from the camera that stays perfectly clear. Keeps the gameplay plane readable.")] public float fogStartDistance = 11f;
    [Range(0, 1)] public float fogMaxOpacity = 0.6f;
    [Tooltip("Color that distant things get multiplied with (water absorbs red first).")] public Color absorptionTint = new Color(0.55f, 0.86f, 0.95f);
    [Min(0)] public float absorption = 0.025f;
    [Range(0, 1), Tooltip("Wobble of the picture while under water.")] public float distortion = 0.25f;

    [Header("Light shafts")]
    public Color shaftColor = new Color(0.45f, 0.85f, 0.9f);
    [Min(0)] public float shaftIntensity = 0.12f;
    [Min(0.01f)] public float shaftFrequency = 0.45f;
    public float shaftSlant = 0.35f;
    [Min(0.1f), Tooltip("How deep the shafts reach.")] public float shaftDepth = 6f;

    [Header("Caustics")]
    [Min(0)] public float causticIntensity = 0.7f;
    [Min(0.01f)] public float causticScale = 0.8f;
    public float causticSpeed = 0.9f;
    [Min(0.1f)] public float causticDepth = 7f;

    [Header("Surface")]
    public Color surfaceColor = new Color(0.03f, 0.27f, 0.38f);
    [Range(0, 1), Tooltip("How murky the water looks when seen from above.")] public float surfaceOpacity = 0.35f;
    [Range(0, 1)] public float reflectivity = 0.85f;
    [Tooltip("Color of the bright ripples seen from below.")] public Color undersideColor = new Color(0.35f, 0.78f, 0.85f);
    [Range(0, 1), Tooltip("How well things above water (the fisherman) show through when looking up from below.")] public float undersideSeeThrough = 0.55f;
    public Color foamColor = new Color(0.85f, 0.96f, 1f, 0.5f);
    [Min(0)] public float foamWidth = 0.25f;
    [Tooltip("Line drawn where the camera crosses the surface.")] public Color waterlineColor = new Color(0.8f, 0.97f, 1f, 0.8f);
    [Min(0), Tooltip("Thickness of that line in pixels.")] public float waterlineWidth = 5f;

    [Header("Backdrop seen from below")]
    [Min(0), Tooltip("Surface closer than this covers the painted backdrop.")] public float backdropFadeStart = 7f;
    [Min(0), Tooltip("Surface farther than this lets the backdrop show completely.")] public float backdropFadeEnd = 22f;
    [Range(0, 1), Tooltip("How much the near surface covers the backdrop. 1 = hides it.")] public float backdropCover = 0.6f;

    [Header("Sky above water")]
    public Color skyHorizon = new Color(0.78f, 0.86f, 0.9f);
    public Color skyZenith = new Color(0.25f, 0.48f, 0.78f);
    public Color cloudColor = new Color(0.97f, 0.97f, 0.98f);
    [Range(0, 1)] public float cloudAmount = 0.6f;
    public Color sunColor = new Color(1f, 0.9f, 0.7f);
    [Min(0)] public float sunIntensity = 1.2f;
    [Range(-180, 180), Tooltip("0 = straight ahead (+Z), positive = to the right.")] public float sunAzimuth = 25f;
    [Range(0, 90)] public float sunElevation = 14f;
    [Min(0), Tooltip("Above the water line, anything farther than this from the camera is the underwater backdrop and gets replaced by sky.")]
    public float backdropDistance = 40f;

    static readonly List<WaterSurface> s_instances = new List<WaterSurface>();

    /// <summary>The water that is currently rendered, or null.</summary>
    public static WaterSurface Active => s_instances.Count > 0 ? s_instances[s_instances.Count - 1] : null;

    /// <summary>Clock shared by the shader and <see cref="GetHeight"/>.</summary>
    public static float CurrentTime => Application.isPlaying ? Time.time : Time.realtimeSinceStartup % 3600f;

    /// <summary>Height of the calm water.</summary>
    public float Level => transform.position.y;

    void OnEnable() => s_instances.Add(this);
    void OnDisable() => s_instances.Remove(this);

    /// <summary>World-space height of the waves above/below the given point. Matches what is on screen.</summary>
    public float GetHeight(Vector3 position)
    {
        // Keep in sync with WaveHeight() in AtmosphereComposite.shader
        float k = 2f * Mathf.PI / waveLength;
        float t = CurrentTime * waveSpeed;
        float x = position.x, z = position.z;
        float h = 0.55f * Mathf.Sin((x * 0.970f + z * 0.243f) * k + t)
                + 0.30f * Mathf.Sin((x * -0.800f + z * 0.600f) * k * 1.87f + t * 1.37f)
                + 0.15f * Mathf.Sin((x * 0.330f + z * -0.944f) * k * 3.71f + t * 1.93f);
        return Level + h * waveHeight;
    }

    public bool IsUnderwater(Vector3 position) => position.y < GetHeight(position);

    internal void Apply(Material m)
    {
        m.SetFloat("_WaterLevel", Level);
        m.SetVector("_Waves", new Vector4(waveHeight, 2f * Mathf.PI / waveLength, CurrentTime * waveSpeed, 0));
        m.SetVector("_Ripples", new Vector4(rippleStrength, rippleScale, 0, 0));

        m.SetVector("_ShallowColor", Linear(shallowColor));
        m.SetVector("_DeepColor", Linear(deepColor));
        m.SetVector("_WaterFog", new Vector4(fogDensity, fogStartDistance, fogMaxOpacity, colorDepth));
        m.SetVector("_AbsorptionTint", Linear(absorptionTint));
        m.SetVector("_Absorption", new Vector4(absorption, distortion, 0, 0));

        m.SetVector("_ShaftColor", Linear(shaftColor) * shaftIntensity);
        m.SetVector("_Shafts", new Vector4(shaftFrequency, shaftSlant, shaftDepth, 0));
        m.SetVector("_Caustics", new Vector4(causticIntensity, causticScale, causticSpeed, causticDepth));

        m.SetVector("_SurfaceColor", WithAlpha(Linear(surfaceColor), surfaceOpacity));
        m.SetVector("_UndersideColor", WithAlpha(Linear(undersideColor), undersideSeeThrough));
        m.SetFloat("_Reflectivity", reflectivity);
        m.SetVector("_BackdropReveal", new Vector4(backdropFadeStart, Mathf.Max(backdropFadeEnd, backdropFadeStart + 0.01f), backdropCover, 0));
        m.SetVector("_FoamColor", Linear(foamColor));
        m.SetFloat("_FoamWidth", foamWidth);
        m.SetVector("_WaterlineColor", Linear(waterlineColor));
        m.SetFloat("_WaterlineWidth", waterlineWidth);

        m.SetVector("_SkyHorizon", Linear(skyHorizon));
        m.SetVector("_SkyZenith", Linear(skyZenith));
        m.SetVector("_CloudColor", WithAlpha(Linear(cloudColor), cloudAmount));
        m.SetVector("_SunColor", Linear(sunColor) * sunIntensity);
        m.SetVector("_SunDirection", Quaternion.Euler(-sunElevation, sunAzimuth, 0) * Vector3.forward);
        m.SetFloat("_BackdropDistance", backdropDistance);
    }

    internal static Vector4 Linear(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
    static Vector4 WithAlpha(Vector4 v, float a) => new Vector4(v.x, v.y, v.z, a);

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        var center = transform.position;
        for (int i = -5; i <= 5; ++i)
        {
            Gizmos.DrawLine(center + new Vector3(i * 4, 0, -20), center + new Vector3(i * 4, 0, 20));
            Gizmos.DrawLine(center + new Vector3(-20, 0, i * 4), center + new Vector3(20, 0, i * 4));
        }
    }
}
