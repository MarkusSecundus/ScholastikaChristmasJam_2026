using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

static class AtmosphereMenu
{
    const string SetUpPath = "GameObject/Atmosphere/Set Up Water And Fog In This Scene";

    /// <summary>Adds water, height fog and one local fog to the open scene, with values made for SampleScene 1.</summary>
    [MenuItem(SetUpPath, false, 0)]
    static void SetUpScene()
    {
        var existing = UnityEngine.Object.FindFirstObjectByType<WaterSurface>(FindObjectsInactive.Include);
        if (existing)
        {
            Selection.activeGameObject = existing.gameObject;
            Debug.Log("This scene already has water.", existing);
            return;
        }

        Undo.SetCurrentGroupName("Set up water and fog");
        var root = new GameObject("Atmosphere");
        Undo.RegisterCreatedObjectUndo(root, "Set up water and fog");

        var water = Child<WaterSurface>(root, "Water", new Vector3(0, 9.4f, 0), Vector3.one);
        Child<HeightFog>(root, "Height Fog", new Vector3(0, 0.8f, 0), Vector3.one);
        Child<LocalFogVolume>(root, "Local Fog", new Vector3(6, 1.2f, 12), new Vector3(16, 4, 8));

        // The floor of SampleScene 1 is see-through, so it needs to be told to count for the fog.
        var floor = GameObject.Find("Plane");
        if (floor && floor.GetComponent<Renderer>() && !floor.GetComponent<FogDepth>())
            Undo.AddComponent<FogDepth>(floor);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = water;
        Debug.Log("Water and fog added. Save the scene (Ctrl+S) to keep them.", water);
    }

    static GameObject Child<T>(GameObject root, string name, Vector3 position, Vector3 scale) where T : Component
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Set up water and fog");
        go.transform.SetParent(root.transform);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.AddComponent<T>();
        return go;
    }

    [MenuItem("GameObject/Atmosphere/Water Surface", false, 20)]
    static void Water(MenuCommand command) => Create<WaterSurface>(command, "Water", Vector3.one);

    [MenuItem("GameObject/Atmosphere/Height Fog", false, 20)]
    static void Fog(MenuCommand command) => Create<HeightFog>(command, "Height Fog", Vector3.one);

    [MenuItem("GameObject/Atmosphere/Local Fog Volume", false, 20)]
    static void LocalFog(MenuCommand command) => Create<LocalFogVolume>(command, "Local Fog", new Vector3(5, 3, 4));

    static void Create<T>(MenuCommand command, string name, Vector3 scale) where T : Component
    {
        var go = new GameObject(name, typeof(T));
        go.transform.localScale = scale;
        // Place in front of the Scene view camera, unless created as a child of something.
        if (command.context is GameObject parent) GameObjectUtility.SetParentAndAlign(go, parent);
        else if (SceneView.lastActiveSceneView) go.transform.position = SceneView.lastActiveSceneView.pivot;
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        Selection.activeGameObject = go;
    }
}
