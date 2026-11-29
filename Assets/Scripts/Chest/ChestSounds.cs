using System;
using UnityEngine;

/// <summary>Placeholder sounds synthesized in code. Replace them by assigning clips on <see cref="TreasureChest"/>.</summary>
public static class ChestSounds
{
	const int Rate = 44100;

	public static AudioClip Charge(float duration)
	{
		var random = new System.Random(1);
		double phase = 0;
		return Make("ChestCharge", duration, t =>
		{
			float k = t / duration;
			phase += 2 * Math.PI * Mathf.Lerp(110f, 520f, k * k) / Rate;
			float tremolo = 0.6f + 0.4f * Mathf.Sin(t * Mathf.Lerp(30f, 110f, k));
			float rattle = (float)(random.NextDouble() * 2 - 1) * (Mathf.Repeat(t * Mathf.Lerp(7f, 22f, k), 1f) < 0.12f ? 0.5f : 0f);
			return ((float)Math.Sin(phase) * 0.35f * tremolo + rattle * 0.4f) * Mathf.Clamp01(k * 2f + 0.15f);
		});
	}

	public static AudioClip Burst()
	{
		var random = new System.Random(2);
		float low = 0f;
		float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
		return Make("ChestBurst", 2.2f, t =>
		{
			low = Mathf.Lerp(low, (float)(random.NextDouble() * 2 - 1), 0.08f);
			float boom = low * 1.6f * Mathf.Exp(-t * 7f) + Mathf.Sin(2f * Mathf.PI * 65f * t) * 0.5f * Mathf.Exp(-t * 5f);

			float fanfare = 0f;
			for (int i = 0; i < notes.Length; ++i)
			{
				float local = t - 0.12f - i * 0.09f;
				if (local < 0f) continue;
				float wave = Mathf.Sin(2f * Mathf.PI * notes[i] * local) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[i] * local);
				fanfare += wave * Mathf.Exp(-local * 2.6f) * 0.13f;
			}
			return boom * 0.6f + fanfare;
		});
	}

	static AudioClip Make(string name, float duration, Func<float, float> sample)
	{
		var data = new float[Mathf.CeilToInt(duration * Rate)];
		for (int i = 0; i < data.Length; ++i)
			data[i] = Mathf.Clamp(sample((float)i / Rate), -1f, 1f);
		var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
		clip.SetData(data, 0);
		return clip;
	}
}
