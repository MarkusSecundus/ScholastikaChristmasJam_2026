using MarkusSecundus.Utils.Behaviors.Automatization;
using MarkusSecundus.Utils.Randomness;
using System;
using UnityEngine;

namespace MarkusSecundus.Utils
{
    public class SpriteRandomizer : MonoBehaviour, IRandomizer
    {
        [SerializeField] SpriteRenderer _target;
        [SerializeField] Sprite[] _sprites;

		public void Randomize(System.Random random)
		{
			_target.sprite = _sprites.Choice(random);
		}
	}
}
