using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Opaque objects and sprites are fogged by their own distance automatically.
/// Add this to a transparent mesh (like the floor plane) that should be too.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Renderer))]
public class FogDepth : MonoBehaviour
{
    internal static readonly List<Renderer> All = new List<Renderer>();

    Renderer _renderer;

    void OnEnable()
    {
        _renderer = GetComponent<Renderer>();
        All.Add(_renderer);
    }

    void OnDisable() => All.Remove(_renderer);
}
