using UnityEngine;

/// <summary>Paints the light effect textures of the chest in code.</summary>
public static class ChestArt
{
	/// <summary>Soft round glow, white so it can be tinted.</summary>
	public static Color32[] Glow(int size)
	{
		return Paint(size, size, (u, v) =>
		{
			float r = new Vector2(u * 2f - 1f, v * 2f - 1f).magnitude;
			float a = Mathf.Clamp01(1f - r);
			return new Color(1f, 1f, 1f, a * a);
		});
	}

	/// <summary>Sunburst of light rays, white so it can be tinted.</summary>
	public static Color32[] Rays(int size)
	{
		return Paint(size, size, (u, v) =>
		{
			var p = new Vector2(u * 2f - 1f, v * 2f - 1f);
			float r = p.magnitude;
			float angle = Mathf.Atan2(p.y, p.x);
			float beam = Mathf.Clamp01(Mathf.Sin(angle * 11f) * 1.6f + 0.15f * Mathf.Sin(angle * 5f));
			float a = beam * Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
			return new Color(1f, 1f, 1f, a);
		});
	}

	// 2x2 supersampling for smooth edges.
	static Color32[] Paint(int width, int height, System.Func<float, float, Color> shade)
	{
		var pixels = new Color32[width * height];
		for (int y = 0; y < height; ++y)
		{
			for (int x = 0; x < width; ++x)
			{
				float r = 0f, g = 0f, b = 0f, a = 0f;
				for (int s = 0; s < 4; ++s)
				{
					var c = shade((x + 0.25f + 0.5f * (s % 2)) / width, (y + 0.25f + 0.5f * (s / 2)) / height);
					r += c.r * c.a;
					g += c.g * c.a;
					b += c.b * c.a;
					a += c.a;
				}
				if (a > 0f) pixels[y * width + x] = new Color(r / a, g / a, b / a, a / 4f);
			}
		}
		return pixels;
	}
}
