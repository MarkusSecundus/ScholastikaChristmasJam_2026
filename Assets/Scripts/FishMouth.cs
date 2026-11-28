using UnityEngine;

public class FishMouth : MonoBehaviour
{
	PlayerFishController _base;
	private void Start()
	{
		_base = GetComponentInParent<PlayerFishController>();
	}

	private void OnTriggerEnter2D(Collider2D collision)
	{
		var food = collision?.attachedRigidbody?.GetComponent<FoodPiece>();
		if (!food) return;
		_base.Feed(food.Value);
		Destroy(food.gameObject);
	}
}
