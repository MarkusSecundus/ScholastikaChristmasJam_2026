using MarkusSecundus.Utils.Behaviors.Automatization;
using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System;
using UnityEngine;

public class HookTipController : MonoBehaviour, IRandomizer
{
	[SerializeField] IPointsSupplier _points;
	[SerializeField] FoodPiece _foodPrototype;
	[SerializeField] Interval<int> _foodCount;
	[SerializeField] Transform _foodContainer;
	public void Randomize(System.Random random)
	{
		var foodCount = random.Next(_foodCount);
		for(int t = 0; t < foodCount; ++t)
		{
			var point = _points.GetRandomPointInVolume(random);
			FoodPiece newPiece = _foodPrototype.InstantiatePrototype(_foodContainer, point);
		}
	}

}
