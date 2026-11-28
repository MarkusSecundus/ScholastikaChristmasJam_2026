using UnityEngine;

namespace MarkusSecundus.Utils
{
    public class RotationMaintainer2D : MonoBehaviour
    {
		//Rigidbody2D _rb;
		//float _ogRotation;
		//[SerializeField] float _rotationThreshold = 45.0f;
		//private void Start()
		//{
		//    _rb = GetComponent<Rigidbody2D>();
		//    _ogRotation = _rb.rotation;
		//}
		//void FixedUpdate()
		//{
		//    var rotDelta = _ogRotation - _rb.rotation;
		//
		//
		//    Debug.Log($"rot: {_rb.rotation}, og: {_ogRotation}, delta: {rotDelta}", this);
		//	if (Mathf.Abs(rotDelta) > _rotationThreshold)
		//    {
		//        _rb.AddTorque(-rotDelta);
		//    }
		//}


		[Header("Rotation Interval (Degrees)")]
		[Tooltip("Minimum allowed angle in degrees.")]
		[SerializeField] private float minAngle = -45f;

		[Tooltip("Maximum allowed angle in degrees.")]
		[SerializeField] private float maxAngle = 45f;

		[Header("Torque Settings")]
		[Tooltip("How strongly it pushes back toward the interval.")]
		[SerializeField] private float springStrength = 10f;

		[Tooltip("Damping to prevent overshooting and oscillation.")]
		[SerializeField] private float damping = 2f;

		[Tooltip("Maximum torque applied to correct the rotation.")]
		[SerializeField] private float maxTorque = 50f;

		[Header("Space")]
		[Tooltip("Check to clamp relative to parent rotation instead of world space.")]
		[SerializeField] private bool useLocalRotation = false;

		private Rigidbody2D rb;

		private void Awake()
		{
			rb = GetComponent<Rigidbody2D>();
		}

		private void FixedUpdate()
		{
			// Ensure minAngle isn't greater than maxAngle if tweaked in the Inspector
			if (minAngle > maxAngle)
			{
				(minAngle, maxAngle) = (maxAngle, minAngle);
			}

			float currentAngle = GetNormalizedCurrentAngle();
			float targetAngle = Mathf.Clamp(currentAngle, minAngle, maxAngle);

			// Calculate the shortest angular distance back into the allowed interval
			float angleError = Mathf.DeltaAngle(currentAngle, targetAngle);

			// Only apply corrective torque if we are outside the allowed interval
			if (!Mathf.Approximately(angleError, 0f))
			{
				// PD Controller: Spring force pulls it back, damping resists current spin speed
				float desiredTorque = (angleError * springStrength) - (rb.angularVelocity * damping);

				// Cap the torque to the specified maximum
				float clampedTorque = Mathf.Clamp(desiredTorque, -maxTorque, maxTorque);

				rb.AddTorque(clampedTorque, ForceMode2D.Force);
			}
		}

		private float GetNormalizedCurrentAngle()
		{
			float rawAngle = rb.rotation;

			if (useLocalRotation && transform.parent != null)
			{
				rawAngle -= transform.parent.eulerAngles.z;
			}

			// Convert Unity's 0..360 angle into -180..180 for intuitive inspector bounds
			return Mathf.DeltaAngle(0f, rawAngle);
		}

		// Visualizes the allowed rotation arc in the Scene view
		private void OnDrawGizmosSelected()
		{
			float baseAngle = (useLocalRotation && transform.parent != null)
				? transform.parent.eulerAngles.z
				: 0f;

			Vector3 minDir = Quaternion.Euler(0, 0, baseAngle + minAngle) * Vector3.up;
			Vector3 maxDir = Quaternion.Euler(0, 0, baseAngle + maxAngle) * Vector3.up;

			Gizmos.color = Color.green;
			Gizmos.DrawRay(transform.position, minDir * 1.5f);
			Gizmos.DrawRay(transform.position, maxDir * 1.5f);
		}
	}
}
