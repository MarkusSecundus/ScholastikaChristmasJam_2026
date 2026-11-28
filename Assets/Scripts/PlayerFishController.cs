using MarkusSecundus.Utils.Geometry;
using MarkusSecundus.Utils.Physics;
using MarkusSecundus.Utils.Primitives;
using System;
using TMPro;
using UnityEngine;

public class PlayerFishController : MonoBehaviour
{
    [SerializeField] float _swimInterval_seconds = 0.3f;
    [SerializeField] float _swimForce = 10f;
    [SerializeField] AnimationCurve _swimForceCurve;
    [SerializeField] float _nearDistance;
    [SerializeField] ForceMode _movementMode;

    Rigidbody _rb;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        var targetRay = Camera.main.ScreenPointToRay(Input.mousePosition);
        var targetPos = targetRay.Intersect(new Plane(targetRay.direction, transform.position)).Value.With(z: _rb.position.z);
        var currentPos = _rb.position;
        var targetVelocity = targetPos - currentPos;
        var velNormalized = targetVelocity.normalized;

        float swimForce = _swimForce * _swimForceCurve.Evaluate(Time.time.Mod(_swimInterval_seconds));

        float targetRotation = Mathf.Atan2(velNormalized.y, velNormalized.x) * Mathf.Rad2Deg;
        Quaternion actualTargetRotation = Mathf.Abs(targetRotation) > 90.0f ? Quaternion.Euler(0, 180.0f, -targetRotation + 180.0f) : Quaternion.Euler(0, 0, targetRotation);

        Debug.Log($"velocity: {_rb.angularVelocity}, rb: {_rb.rotation.eulerAngles}, target: {targetRotation}");

		var targetVelocityRaw = targetPos - _rb.position;
		var distance = targetVelocityRaw.Magnitude(out var targetVelocityNormalized);
		float t = (distance < _nearDistance ? (distance / _nearDistance) : 1.0f);

		_rb.SteerToVelocity(transform.right.normalized * t * swimForce, float.MaxValue, _movementMode);

		_rb.rotation = Quaternion.Slerp(_rb.rotation, actualTargetRotation, Mathf.Pow(Time.deltaTime, 0.75f) * t);
        
    }
}
