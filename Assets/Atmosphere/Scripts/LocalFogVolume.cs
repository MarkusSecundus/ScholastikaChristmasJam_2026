using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A cloud of fog placed in the scene. Move, rotate and scale the object to shape it.
/// </summary>
[ExecuteAlways]
public class LocalFogVolume : MonoBehaviour
{
    public enum Shape { Box, Ellipsoid }

    /// <summary>The shader has room for this many volumes. Extra ones (the farthest) are not drawn.</summary>
    public const int MaxVisible = 8;

    public Shape shape = Shape.Ellipsoid;
    public Color color = new Color(0.15f, 0.43f, 0.46f);
    [Min(0), Tooltip("Fog per metre in the middle of the volume.")] public float density = 0.35f;
    [Range(0.01f, 1f), Tooltip("How soft the border is.")] public float edgeSoftness = 0.7f;
    [Range(0, 1), Tooltip("0 = smooth, 1 = very patchy.")] public float noiseStrength = 0.8f;
    [Min(0.01f)] public float noiseScale = 0.6f;
    [Tooltip("How the noise drifts, in metres per second.")] public Vector3 drift = new Vector3(0.25f, 0.08f, 0f);

    internal static readonly List<LocalFogVolume> All = new List<LocalFogVolume>();

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void OnDrawGizmos() => DrawGizmo(0.25f);
    void OnDrawGizmosSelected() => DrawGizmo(0.9f);

    void DrawGizmo(float alpha)
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(color.r, color.g, color.b, alpha);
        if (shape == Shape.Box) Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        else Gizmos.DrawWireSphere(Vector3.zero, 0.5f);
        Gizmos.matrix = Matrix4x4.identity;
    }
}
