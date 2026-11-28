using MarkusSecundus.Utils.Geometry;
using MarkusSecundus.Utils.Physics;
using MarkusSecundus.Utils.Primitives;
using System;
using TMPro;
using UnityEngine;

public class PlayerFishController : MonoBehaviour
{
    [SerializeField] float _swimForce = 10f;
    [SerializeField] float _nearDistance;
    [SerializeField] AnimationCurve _nearDistanceFactor;
    [SerializeField] AnimationCurve _rotationSlerpFactor;

    Rigidbody2D _rb;

    public void Feed(int value)
    {
        Debug.Log($"Fed for {value}!", this);
    }

    void Start()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    void FixedUpdate()
    {
        var targetRay = Camera.main.ScreenPointToRay(Input.mousePosition);
        var targetPos = targetRay.Intersect(new Plane(targetRay.direction, transform.position)).Value.With(z: transform.position.z);
        var currentPos = transform.position;
        var targetVelocity = targetPos - currentPos;
        var velNormalized = targetVelocity.normalized;

        float swimForce = _swimForce;

        float targetRotation = Mathf.Atan2(velNormalized.y, velNormalized.x) * Mathf.Rad2Deg;
        Quaternion actualTargetRotation = Mathf.Abs(targetRotation) > 90.0f ? Quaternion.Euler(0, 180.0f, -targetRotation + 180.0f) : Quaternion.Euler(0, 0, targetRotation);

        //Debug.Log($"velocity: {_rb.angularVelocity}, rb: {_rb.rotation}, transform: {transform.rotation.eulerAngles}, target: {targetRotation}");

		var targetVelocityRaw = targetPos - transform.position;
		var distance = targetVelocityRaw.Magnitude(out var targetVelocityNormalized);
		float t = (distance < _nearDistance ? _nearDistanceFactor.Evaluate(distance / _nearDistance) : 1.0f);

		_rb.SteerToVelocity(transform.right.xy().normalized * t * swimForce, float.MaxValue);

        transform.rotation = Quaternion.Slerp(transform.rotation, actualTargetRotation, _rotationSlerpFactor.Evaluate(Time.deltaTime) * t);
        
    }
}
