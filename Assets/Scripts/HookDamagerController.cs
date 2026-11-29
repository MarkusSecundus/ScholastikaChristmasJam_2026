using MarkusSecundus.Utils.Behaviors.Automatization;
using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System;
using UnityEngine;

public class HookDamagerController : MonoBehaviour
{

	public void OnTriggerEnter2D(Collider2D collision)
	{
		Debug.Log($"Hook {name} is colliding with {collision.gameObject}", this);
		if (collision.gameObject.CompareTag("FishMouthDamager")) 
		{
			var fish = collision.GetComponentInParent<PlayerFishController>();
			if (fish.IsBig)
			{
				// the big fish is too strong to be hooked - it takes the bait and drags the fisherman down
				var fisherman = GetComponentInParent<FishermanController>();
				if (fisherman) fisherman.TryGetCaught(fish, this);
				return;
			}
			fish.DoDamage(GetComponentInParent<HookController>());
		}
	}

}
