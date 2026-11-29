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
			collision.GetComponentInParent<PlayerFishController>().DoDamage(GetComponentInParent<HookController>());
		}
	}

}
