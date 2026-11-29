using MarkusSecundus.Utils.Behaviors.Automatization;
using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class FishermanSpawner : MonoBehaviour
{
	[SerializeField] IPointsSupplier points;
	[SerializeField] Interval<float> spawnPeriod_seconds;
	[SerializeField] FishermanController[] fishermen;
	[SerializeField] Transform fishermenContainer;
	[SerializeField] int maxFishermenCount = 10;
	System.Random _rand = new System.Random();
	private void Start()
	{

		StartCoroutine(impl());
		IEnumerator impl()
		{
			var shuf = new Shuffler<FishermanController>(_rand, fishermen, 2);
			while (true)
			{
				float wait = _rand.Next(spawnPeriod_seconds);
				yield return new WaitForSeconds(wait);
				if (fishermenContainer.childCount >= maxFishermenCount)
					continue;
				var toSpawn = shuf.Next();
				DoSpawn(toSpawn);
			}
		}
	}

	[SerializeField] float fishermanRadius = 5f;
	void DoSpawn(FishermanController prototype)
	{
		const int NUM_RETRIES = 10;
		for(int i = 0; i < NUM_RETRIES; ++i)
		{
			var point = points.GetRandomPoint(_rand);
			if (Physics2D.OverlapCircle(point, fishermanRadius, 1 << 6 /* fisherman in layer 6 */))
				continue;
			var fisherman = prototype.InstantiatePrototype(fishermenContainer, point);
			IRandomizer.RandomizeAll(fisherman.gameObject, _rand);
			return;
		}
		Debug.LogWarning("Too overcrowded - couldn't find where to place the fisherman!", this);
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.DrawWireSphere(transform.position, fishermanRadius);
	}
}