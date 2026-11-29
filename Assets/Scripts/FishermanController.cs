using MarkusSecundus.Utils.Behaviors.Automatization;
using MarkusSecundus.Utils.Behaviors.Cosmetics;
using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System;
using System.Collections;
using Unity.Mathematics;
using UnityEngine;

public class FishermanController : MonoBehaviour
{
	[SerializeField] Interval<float> timeout_seconds = new Interval<float>(10f, 30f);

	[Header("Caught by the big fish")]
	[SerializeField] float pullInDepth = 4f;
	[SerializeField] float sinkSpeed = 3f;
	[SerializeField] float sinkDuration_seconds = 3f;
	[SerializeField] int foodValue = 30;

	float _timeout;
	bool _isCaught;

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


	public void TryGetCaught(PlayerFishController fish, Component bitePoint)
	{
		if (_isCaught || fish.IsDragging || fish.IsDead) return;
		var hook = GetComponentInChildren<HookController>();
		var tip = bitePoint.GetComponentInParent<HookTipController>();
		if (!hook || hook.IsPullingOut || !tip) return;

		_isCaught = true;
		fish.IsDragging = true;
		StartCoroutine(DragUnder(fish, hook, tip, bitePoint.transform.position));
	}

	IEnumerator DragUnder(PlayerFishController fish, HookController hook, HookTipController tip, Vector2 bitePosition)
	{
		// feed everything at once - feeding piece by piece would stack one eating sound per piece
		int baitValue = 0;
		foreach (var food in tip.GetComponentsInChildren<FoodPiece>())
		{
			baitValue += food.Value;
			Destroy(food.gameObject);
		}
		if (baitValue > 0) fish.Feed(baitValue);

		var tipBody = tip.GetComponent<Rigidbody2D>();
		var boat = hook.ChainRoot;
		Vector2 tipOffset = tipBody.position - bitePosition;
		Vector2 anchorOffset = (Vector2)hook.ChainRootPosition.position - boat.position;
		float lineLength = Vector2.Distance(hook.ChainRootPosition.position, tipBody.position);
		float startDepth = boat.position.y;

		// from now on the fish moves the hook and the hook moves the boat, so physics must not fight back
		foreach (var col in GetComponentsInChildren<Collider2D>(true)) col.enabled = false;
		foreach (var behaviour in boat.GetComponents<MonoBehaviour>()) behaviour.enabled = false; // buoyancy, upright spring
		MakeKinematic(boat);
		MakeKinematic(tipBody);

		var wait = new WaitForFixedUpdate();
		while (!fish.IsDead && startDepth - boat.position.y < pullInDepth)
		{
			Vector2 tipTarget = fish.MouthPosition + tipOffset;
			tipBody.MovePosition(tipTarget);

			Vector2 line = tipTarget - (boat.position + anchorOffset);
			float excess = line.magnitude - lineLength;
			if (excess > 0f)
			{
				Vector2 next = boat.position + line.normalized * excess;
				next.y = Mathf.Min(next.y, boat.position.y); // the boat only ever goes down
				boat.MovePosition(next);
				boat.MoveRotation(Mathf.Clamp(-line.x * 4f, -25f, 25f));
			}
			yield return wait;
		}

		fish.IsDragging = false;
		if (!fish.IsDead) fish.Feed(foodValue);
		tipBody.bodyType = RigidbodyType2D.Dynamic;

		var sprites = GetComponentsInChildren<SpriteRenderer>();
		float tilt = boat.rotation >= 0f ? 60f : -60f;
		for (float time = 0f; time < sinkDuration_seconds; time += Time.fixedDeltaTime)
		{
			boat.MovePosition(boat.position + Vector2.down * (sinkSpeed * Time.fixedDeltaTime));
			boat.MoveRotation(Mathf.MoveTowards(boat.rotation, tilt, 45f * Time.fixedDeltaTime));
			float alpha = 1f - time / sinkDuration_seconds;
			foreach (var sprite in sprites)
				if (sprite) sprite.color = sprite.color.With(a: alpha);
			yield return wait;
		}
		Destroy(gameObject);
	}

	static void MakeKinematic(Rigidbody2D body)
	{
		body.bodyType = RigidbodyType2D.Kinematic;
		body.linearVelocity = Vector2.zero;
		body.angularVelocity = 0f;
	}

	void PullOut()
	{
		if (_isCaught) return;
		var hook = GetComponentInChildren<HookController>();
		hook.DoPullOut(() =>
		{
			_fade.FadeOutRenderer(() => {
				Destroy(gameObject);
			}, 2f);
		});
	}
}
