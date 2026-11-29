using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fortnite-style pirate token chest: when the fish swims close, the chest shakes and glows,
/// bursts by itself, loses its glow and reveals the token.
/// Added automatically to the object named "Chestka"; add it by hand to tune it in the inspector.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class TreasureChest : MonoBehaviour
{
	[Header("Trigger")]
	[SerializeField] float _openDistance = 4f;

	[Header("Opening")]
	[SerializeField] float _chargeDuration = 2.8f;
	[SerializeField] Color _glowColor = new Color(1f, 0.78f, 0.22f);

	[Header("Reward")]
	[SerializeField] float _rewardDuration = 4.5f;
	[SerializeField] UnityEvent _onTokenFound;

	[Header("Optional overrides")]
	[SerializeField] Sprite _tokenSprite;
	[SerializeField] AudioClip _chargeSound;
	[SerializeField] AudioClip _burstSound;

	class Layer
	{
		public SpriteRenderer Source;
		public Vector3 Position, Scale;
		public Quaternion Rotation;
		public Color Color;
	}

	class Spark
	{
		public RectTransform Rect;
		public Vector2 Velocity;
		public float Age, Lifetime, Spin;
	}

	readonly List<Layer> _layers = new List<Layer>();
	readonly List<Spark> _sparks = new List<Spark>();
	readonly List<Object> _generated = new List<Object>();

	PlayerFishController _player;
	SpriteRenderer _renderer;
	AudioSource _audio;
	Canvas _canvas;
	RectTransform _glow, _rays, _token;
	Image _flash;
	Sprite _glowSprite, _raysSprite;
	bool _opened;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Register()
	{
		SceneManager.sceneLoaded -= AttachToChests;
		SceneManager.sceneLoaded += AttachToChests;
	}

	static void AttachToChests(Scene scene, LoadSceneMode mode)
	{
		if (FindAnyObjectByType<TreasureChest>()) return;
		foreach (var root in scene.GetRootGameObjects())
			foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>())
				if (renderer.name == "Chestka")
					renderer.gameObject.AddComponent<TreasureChest>();
	}

	void Start()
	{
		_renderer = GetComponent<SpriteRenderer>();
		_player = FindAnyObjectByType<PlayerFishController>();
		_audio = gameObject.AddComponent<AudioSource>();
		_audio.playOnAwake = false;

		CollectLayers();
		BuildUI();
		if (!_chargeSound) _chargeSound = Keep(ChestSounds.Charge(_chargeDuration));
		if (!_burstSound) _burstSound = Keep(ChestSounds.Burst());
	}

	void OnDestroy()
	{
		if (_canvas) Destroy(_canvas.gameObject);
		foreach (var item in _generated) Destroy(item);
	}

	// The chest is drawn by several stacked copies of the same sprite, they all have to move together.
	void CollectLayers()
	{
		var siblings = transform.parent ? transform.parent.GetComponentsInChildren<SpriteRenderer>() : new[] { _renderer };
		foreach (var renderer in siblings)
		{
			if (renderer.sprite != _renderer.sprite) continue;
			if (Vector2.Distance(renderer.transform.position, transform.position) > 0.5f) continue;
			var t = renderer.transform;
			_layers.Add(new Layer { Source = renderer, Position = t.localPosition, Scale = t.localScale, Rotation = t.localRotation, Color = renderer.color });
		}
	}

	void Update()
	{
		if (!_canvas) return;
		UpdateSparks();
		if (!_opened && IsPlayerNear()) StartCoroutine(Open());
	}

	bool IsPlayerNear() => _player && Camera.main && Vector2.Distance(_player.transform.position, _renderer.bounds.center) <= _openDistance;

	/// <summary>Plays the whole opening sequence once.</summary>
	public IEnumerator Open()
	{
		if (_opened) yield break;
		_opened = true;

		// 1) charging: shaking, growing glow, sparks leaking out
		_audio.PlayOneShot(_chargeSound);
		_glow.gameObject.SetActive(true);
		_rays.gameObject.SetActive(true);
		float nextSpark = 0f;
		for (float t = 0f; t < _chargeDuration; t += Time.deltaTime)
		{
			float k = t / _chargeDuration;
			float shake = k * k;
			foreach (var layer in _layers)
			{
				var tr = layer.Source.transform;
				tr.localPosition = layer.Position + (Vector3)(Random.insideUnitCircle * 0.22f * shake);
				tr.localRotation = layer.Rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 45f) * 9f * shake);
				tr.localScale = layer.Scale * (1f + 0.14f * k + 0.05f * k * Mathf.Sin(t * 22f));
				layer.Source.color = Color.Lerp(layer.Source.color, _glowColor, Time.deltaTime * 1.5f * k);
			}

			Vector2 center = ToCanvas(_renderer.bounds.center);
			Place(_glow, center, 250f + 450f * k, _glowColor, 0.15f + 0.5f * k);
			Place(_rays, center, 200f + 800f * k, _glowColor, 0.55f * k);
			_rays.localRotation = Quaternion.Euler(0f, 0f, t * 40f);

			if (t >= nextSpark)
			{
				Burst(center, 2, 450f);
				nextSpark = t + Mathf.Lerp(0.2f, 0.04f, k);
			}
			yield return null;
		}

		// 2) explosion: flash, sparks everywhere, the chest loses its glow
		_audio.PlayOneShot(_burstSound);
		foreach (var layer in _layers)
		{
			layer.Source.color = layer.Color;
			if (layer.Source.name.Contains("Glow")) layer.Source.enabled = false;
		}
		Vector2 origin = ToCanvas(_renderer.bounds.center);
		Burst(origin, 90, 1300f);
		_token.gameObject.SetActive(true);
		_onTokenFound?.Invoke();

		// 3) reward: token rises and spins
		var canvasRect = (RectTransform)_canvas.transform;
		for (float t = 0f; t < _rewardDuration; t += Time.deltaTime)
		{
			float fade = Mathf.Clamp01((_rewardDuration - t) / 0.5f);
			origin = ToCanvas(_renderer.bounds.center);
			Vector2 screenCenter = canvasRect.rect.size * 0.5f;

			float rise = EaseOutBack(Mathf.Clamp01(t / 0.8f));
			Vector2 tokenPos = Vector2.LerpUnclamped(origin, screenCenter, rise)
				+ new Vector2(0f, Mathf.Sin(t * 2.5f) * 12f);
			Place(_token, tokenPos, 360f * Mathf.LerpUnclamped(0.2f, 1f, rise), Color.white, fade);
			// fast coin spin that settles facing the player
			float spin = 1080f * Mathf.Pow(1f - Mathf.Clamp01(t / 1.4f), 2f) + Mathf.Sin(t * 1.7f) * 18f;
			_token.localRotation = Quaternion.Euler(0f, spin, 0f);

			Place(_glow, tokenPos, 750f, _glowColor, 0.75f * fade);
			Place(_rays, tokenPos, 1100f, _glowColor, 0.6f * fade);
			_rays.localRotation = Quaternion.Euler(0f, 0f, t * 25f);

			_flash.color = new Color(1f, 0.95f, 0.75f, Mathf.Clamp01(1f - t / 0.45f) * 0.9f);
			AnimateOpenChest(t);
			yield return null;
		}

		_flash.color = Color.clear;
		_glow.gameObject.SetActive(false);
		_rays.gameObject.SetActive(false);
		_token.gameObject.SetActive(false);
	}

	void AnimateOpenChest(float t)
	{
		foreach (var layer in _layers)
		{
			var tr = layer.Source.transform;
			float squash = Mathf.Sin(t * 20f) * Mathf.Exp(-t * 5f) * 0.18f;
			tr.localPosition = layer.Position;
			tr.localRotation = layer.Rotation;
			tr.localScale = Vector3.Scale(layer.Scale, new Vector3(1f + squash, 1f - squash, 1f));
		}
	}

	void BuildUI()
	{
		var root = new GameObject("TreasureChestUI", typeof(Canvas), typeof(CanvasScaler));
		_canvas = root.GetComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 100;
		var scaler = root.GetComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		_glowSprite = MakeSprite(ChestArt.Glow(128), 128, 128);
		_raysSprite = MakeSprite(ChestArt.Rays(512), 512, 512);
		if (!_tokenSprite) _tokenSprite = Resources.Load<Sprite>("ChestToken");

		_rays = MakeImage("Rays", root.transform, _raysSprite).rectTransform;
		_glow = MakeImage("Glow", root.transform, _glowSprite).rectTransform;
		var token = MakeImage("Token", root.transform, _tokenSprite);
		token.preserveAspect = true;
		_token = token.rectTransform;

		_flash = MakeImage("Flash", root.transform, null);
		_flash.color = Color.clear;
		_flash.rectTransform.anchorMin = Vector2.zero;
		_flash.rectTransform.anchorMax = Vector2.one;
		_flash.rectTransform.offsetMin = _flash.rectTransform.offsetMax = Vector2.zero;

		foreach (var rect in new[] { _rays, _glow, _token })
			rect.gameObject.SetActive(false);
	}

	Image MakeImage(string name, Transform parent, Sprite sprite)
	{
		var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
		image.transform.SetParent(parent, false);
		image.sprite = sprite;
		image.raycastTarget = false;
		image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
		return image;
	}

	Sprite MakeSprite(Color32[] pixels, int width, int height)
	{
		var texture = Keep(new Texture2D(width, height, TextureFormat.RGBA32, false));
		texture.wrapMode = TextureWrapMode.Clamp;
		texture.SetPixels32(pixels);
		texture.Apply();
		return Keep(Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f)));
	}

	T Keep<T>(T item) where T : Object
	{
		_generated.Add(item);
		return item;
	}

	void Burst(Vector2 origin, int count, float speed)
	{
		for (int i = 0; i < count; ++i)
		{
			var image = MakeImage("Spark", _canvas.transform, i % 3 == 0 ? _glowSprite : null);
			image.transform.SetSiblingIndex(_token.GetSiblingIndex());
			image.color = Color.Lerp(_glowColor, Color.white, Random.value * 0.7f);
			image.rectTransform.anchoredPosition = origin;
			image.rectTransform.sizeDelta = Vector2.one * (i % 3 == 0 ? Random.Range(30f, 70f) : Random.Range(7f, 18f));
			_sparks.Add(new Spark
			{
				Rect = image.rectTransform,
				Velocity = Random.insideUnitCircle * speed + new Vector2(0f, speed * 0.25f),
				Lifetime = Random.Range(0.6f, 1.6f),
				Spin = Random.Range(-500f, 500f)
			});
		}
	}

	void UpdateSparks()
	{
		float dt = Time.deltaTime;
		for (int i = _sparks.Count - 1; i >= 0; --i)
		{
			var spark = _sparks[i];
			spark.Age += dt;
			if (spark.Age >= spark.Lifetime)
			{
				Destroy(spark.Rect.gameObject);
				_sparks.RemoveAt(i);
				continue;
			}
			spark.Velocity *= Mathf.Exp(-2.2f * dt);
			spark.Velocity.y -= 380f * dt;
			spark.Rect.anchoredPosition += spark.Velocity * dt;
			spark.Rect.Rotate(0f, 0f, spark.Spin * dt);
			spark.Rect.localScale = Vector3.one * (1f - spark.Age / spark.Lifetime);
		}
	}

	Vector2 ToCanvas(Vector3 world) => (Vector2)Camera.main.WorldToScreenPoint(world) / _canvas.scaleFactor;

	static void Place(RectTransform rect, Vector2 position, float size, Color color, float alpha)
	{
		rect.anchoredPosition = position;
		rect.sizeDelta = Vector2.one * size;
		color.a = alpha;
		rect.GetComponent<Image>().color = color;
	}

	static float EaseOutBack(float x)
	{
		const float overshoot = 1.70158f;
		float y = x - 1f;
		return 1f + (overshoot + 1f) * y * y * y + overshoot * y * y;
	}
}
