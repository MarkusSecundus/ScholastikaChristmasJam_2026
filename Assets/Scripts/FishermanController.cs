using MarkusSecundus.Utils.Behaviors.Automatization;
using MarkusSecundus.Utils.Behaviors.Cosmetics;
using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System;
using Unity.Mathematics;
using UnityEngine;

public class FishermanController : MonoBehaviour
{
	[SerializeField] Interval<float> timeout_seconds = new Interval<float>(10f, 30f);

	float _timeout;

	FadeEffect _fade;
	void Start()
	{
		_fade = GetComponent<FadeEffect>();
		var rand = RandomHelpers.Rand;
		_timeout = rand.Next(timeout_seconds);
		this.InvokeWithDelay(() =>
		{
			PullOut();
		}, _timeout);

		IRandomizer.RandomizeAllDepthFirstOrder(gameObject, rand);
	}


	void PullOut()
	{
		var hook = GetComponentInChildren<HookController>();
		hook.DoPullOut(() =>
		{
			_fade.FadeOutRenderer(() => {
				Destroy(gameObject);
			}, 2f);
		});
	}
}
