using UnityEngine;

public class BuoyancySim : MonoBehaviour
{
	public float waterSurfaceY = 0f;
	public float buoyancyForce = 1500f; // Tune this against your boat's Mass
	public float waterDamping = 3f;

	private Rigidbody2D rb;
	private Collider2D col;

	void Awake() { rb = GetComponent<Rigidbody2D>(); col = GetComponent<Collider2D>(); }

	void FixedUpdate()
	{
		float submergedDepth = Mathf.Clamp01((waterSurfaceY - col.bounds.min.y) / col.bounds.size.y);
		if (submergedDepth <= 0f) return;

		rb.AddForce(Vector2.up * (buoyancyForce * submergedDepth));
		rb.linearVelocity *= 1f - (waterDamping * submergedDepth * Time.fixedDeltaTime);
		rb.angularVelocity *= 1f - (waterDamping * submergedDepth * Time.fixedDeltaTime);
	}

	void OnDrawGizmosSelected()
	{
		Collider2D c = col != null ? col : GetComponent<Collider2D>();
		float halfWidth = c != null ? c.bounds.extents.x + 1f : 2f;

		Gizmos.color = Color.cyan;
		Gizmos.DrawLine(new Vector3(transform.position.x - halfWidth, waterSurfaceY, 0f),
						new Vector3(transform.position.x + halfWidth, waterSurfaceY, 0f));
	}
}
