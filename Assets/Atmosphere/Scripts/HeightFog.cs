using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Global fog that thins out with height. Full density at and below the height of this object, fading above it.
/// Works under water (murky bottom layer) as well as above it (mist).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class HeightFog : MonoBehaviour
{
    public Color color = new Color(0.03f, 0.16f, 0.22f);
    [Min(0), Tooltip("Fog per metre at and below the base height (the Y position of this object).")] public float density = 0.02f;
    [Min(0), Tooltip("How quickly the fog thins out above the base height. 0 = same everywhere.")] public float heightFalloff = 0.6f;
    [Min(0), Tooltip("Distance from the camera that stays clear.")] public float startDistance = 11f;
    [Range(0, 1)] public float maxOpacity = 0.85f;

    static readonly List<HeightFog> s_instances = new List<HeightFog>();
    public static HeightFog Active => s_instances.Count > 0 ? s_instances[s_instances.Count - 1] : null;

    void OnEnable() => s_instances.Add(this);
    void OnDisable() => s_instances.Remove(this);

    internal void Apply(Material m)
    {
        m.SetVector("_HeightFogColor", WaterSurface.Linear(color));
        m.SetVector("_HeightFog", new Vector4(density, transform.position.y, heightFalloff, startDistance));
        m.SetFloat("_HeightFogMaxOpacity", maxOpacity);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.7f, 0.7f, 0.8f, 0.8f);
        Gizmos.DrawWireCube(transform.position, new Vector3(40, 0, 20));
    }
}
