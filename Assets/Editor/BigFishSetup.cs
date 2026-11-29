using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the big fish model and wires it into the PlayerFish prefab. Runs by itself once
/// (while the prefab has no big model assigned), or again from Tools/Setup Big Fish.
/// </summary>
public static class BigFishSetup
{
	const string FbxPath = "Assets/Animations/ryba2_animated.fbx";
	const string ControllerPath = "Assets/Animations/Fich_Animator.controller";
	const string OverridePath = "Assets/Animations/BigFish_Animator.overrideController";
	const string PrefabPath = "Assets/Prefabs/PlayerFish.prefab";
	const string TexturePath = "Assets/Models/fih2_rez.png";
	const string SmallMaterialPath = "Assets/Models/Material.001.mat";
	const string CardboardMaterialPath = "Assets/Models/Material.002.mat";
	const string BigMaterialPath = "Assets/Models/fih2_art.mat";
	const string ModelName = "ryba2_animated";

	[InitializeOnLoadMethod]
	static void AutoRun() => EditorApplication.delayCall += RunIfNeeded;

	static void RunIfNeeded()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating)
		{
			EditorApplication.delayCall += RunIfNeeded;
			return;
		}
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
		if (!prefab || !AssetImporter.GetAtPath(FbxPath)) return;
		var fish = prefab.GetComponent<PlayerFishController>();
		if (new SerializedObject(fish).FindProperty("_bigModel").objectReferenceValue) return;
		Setup();
	}

	[MenuItem("Tools/Setup Big Fish")]
	public static void Setup()
	{
		var clips = ImportModel(CreateMaterial());
		var overrideController = CreateOverrideController(clips);
		WirePrefab(overrideController, clips);
		AssetDatabase.SaveAssets();
		Debug.Log("[BigFishSetup] Done: big fish imported and wired into PlayerFish. Clips: " + string.Join(", ", clips.Select(c => c.name)));
	}

	static Material CreateMaterial()
	{
		if (!AssetDatabase.LoadAssetAtPath<Material>(BigMaterialPath))
			AssetDatabase.CopyAsset(SmallMaterialPath, BigMaterialPath);
		var material = AssetDatabase.LoadAssetAtPath<Material>(BigMaterialPath);
		var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
		material.SetTexture("_BaseMap", texture);
		material.mainTexture = texture;
		EditorUtility.SetDirty(material);
		return material;
	}

	static List<AnimationClip> ImportModel(Material front)
	{
		var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
		importer.animationType = ModelImporterAnimationType.Generic;
		importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
		importer.bakeAxisConversion = true;
		importer.importAnimation = true;
		importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "fih2_art"), front);
		importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Material.002"),
			AssetDatabase.LoadAssetAtPath<Material>(CardboardMaterialPath));

		// same root node as the small fish, so root bone movement behaves identically
		var serialized = new SerializedObject(importer);
		var rootBone = serialized.FindProperty("m_HumanDescription.m_RootMotionBoneName");
		if (rootBone != null)
		{
			rootBone.stringValue = "Bone";
			serialized.ApplyModifiedPropertiesWithoutUndo();
		}
		importer.SaveAndReimport();

		var animations = importer.defaultClipAnimations;
		foreach (var clip in animations)
		{
			clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
			clip.loopTime = true;
			clip.loopPose = clip.name == "Idle";
		}
		importer.clipAnimations = animations;
		importer.SaveAndReimport();

		return AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>()
			.Where(c => !c.name.StartsWith("__preview__")).ToList();
	}

	static AnimatorOverrideController CreateOverrideController(List<AnimationClip> clips)
	{
		var baseController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
		var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath);
		if (!controller)
		{
			controller = new AnimatorOverrideController(baseController);
			AssetDatabase.CreateAsset(controller, OverridePath);
		}
		controller.runtimeAnimatorController = baseController;

		var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
		controller.GetOverrides(overrides);
		for (int i = 0; i < overrides.Count; ++i)
		{
			var original = overrides[i].Key;
			var replacement = clips.FirstOrDefault(c => c.name == original.name);
			if (!replacement) Debug.LogWarning($"[BigFishSetup] No big fish clip for '{original.name}'.");
			overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, replacement);
		}
		controller.ApplyOverrides(overrides);
		EditorUtility.SetDirty(controller);
		return controller;
	}

	static void WirePrefab(AnimatorOverrideController overrideController, List<AnimationClip> clips)
	{
		var root = PrefabUtility.LoadPrefabContents(PrefabPath);
		try
		{
			var serialized = new SerializedObject(root.GetComponent<PlayerFishController>());
			var small = ((Animator)serialized.FindProperty("animator").objectReferenceValue).gameObject;
			var parent = small.transform.parent;

			var old = parent.Find(ModelName);
			if (old) Object.DestroyImmediate(old.gameObject);

			var big = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath), parent);
			big.name = ModelName;
			big.transform.localPosition = small.transform.localPosition;
			big.transform.localRotation = small.transform.localRotation;
			big.transform.localScale = small.transform.localScale;
			foreach (var child in big.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = small.layer;

			var bodyCollider = small.GetComponent<PolygonCollider2D>();
			if (bodyCollider) EditorUtility.CopySerialized(bodyCollider, big.AddComponent<PolygonCollider2D>());

			var animator = big.GetComponent<Animator>();
			if (!animator) animator = big.AddComponent<Animator>();
			animator.runtimeAnimatorController = overrideController;
			animator.applyRootMotion = false;
			big.SetActive(false);

			serialized.FindProperty("_smallModel").objectReferenceValue = small;
			serialized.FindProperty("_bigModel").objectReferenceValue = big;
			serialized.FindProperty("_bigAnimatorOverride").objectReferenceValue = overrideController;
			var idle = serialized.FindProperty("_bigIdleVariants");
			var wiggle = clips.FirstOrDefault(c => c.name == "Idle_Wiggle_01");
			idle.arraySize = wiggle ? 1 : 0;
			if (wiggle) idle.GetArrayElementAtIndex(0).objectReferenceValue = wiggle;
			serialized.ApplyModifiedPropertiesWithoutUndo();

			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(root);
		}
	}
}
