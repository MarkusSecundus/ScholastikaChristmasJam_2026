using MarkusSecundus.Utils.Behaviors.Cosmetics;
using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Geometry;
using MarkusSecundus.Utils.Physics;
using MarkusSecundus.Utils.Primitives;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class PlayerFishController : MonoBehaviour
{
    [SerializeField] float _swimForce = 10f;
    [SerializeField] float _nearDistance;
    [SerializeField] AnimationCurve _nearDistanceFactor;
    [SerializeField] AnimationCurve _rotationSlerpFactor;
    [SerializeField] Transform _fishMouthPoint;
    [SerializeField] Animator animator;
    [SerializeField] float seaHeight = 52f;

    [Header("Idle variants")]
    [SerializeField] List<AnimationClip> _idleVariants = new List<AnimationClip>();
    [SerializeField] AnimationClip _idleVariantPlaceholder;
    [SerializeField] Vector2 _idleVariantDelay = new Vector2(4f, 10f);
    [SerializeField] float _idleSpeedThreshold = 0.15f;
    [SerializeField] float _idleVariantFadeDuration = 0.2f;

    static readonly int SpeedParameter = Animator.StringToHash("Speed");
    static readonly int IdleVariantState = Animator.StringToHash("Idle_Variant");

    Rigidbody2D _rb;
    AnimatorOverrideController _overrideController;
    AnimationClip _lastIdleVariant;
    float _timeToIdleVariant;

    [SerializeField] int GrowthThreshold = 10;
    [SerializeField] float ScaleGrowthCap = 3f;
    [SerializeField] UnityEvent _onGrow;

    [Header("Big fish")]
    [SerializeField] int _bigFishThreshold = 150;
    [SerializeField] float _bigFishScale = 1.4f;
    [SerializeField] float _draggingSwimFactor = 0.6f;
    [SerializeField] GameObject _smallModel;
    [SerializeField] GameObject _bigModel;
    [SerializeField] AnimatorOverrideController _bigAnimatorOverride;
    [SerializeField] List<AnimationClip> _bigIdleVariants = new List<AnimationClip>();
    [SerializeField] UnityEvent _onBecomeBig;

    public bool IsBig { get; private set; }
    public bool IsDragging { get; set; }
    public bool IsDead => _isDead;
    public Vector2 MouthPosition => _fishMouthPoint.position;

    Vector3 _targetScale => _ogScale * (Mathf.Lerp(1f, ScaleGrowthCap, ((1f * _currentFedness) / GrowthThreshold).Clamp01())) * (IsBig ? _bigFishScale : 1f);
    int _currentFedness = 0;
    public void Feed(int value)
    {
        _currentFedness += value;
        if(_currentFedness >= GrowthThreshold)
        {
            _currentFedness = GrowthThreshold;
        }
        _onGrow?.Invoke();
        Debug.Log($"Fed for {value}!", this);
        if (!IsBig && _currentFedness >= Mathf.Min(_bigFishThreshold, GrowthThreshold)) BecomeBig();
    }

    void BecomeBig()
    {
        if (!_bigModel || !_bigAnimatorOverride)
        {
            Debug.LogWarning("Big fish is not set up - run Tools/Setup Big Fish.", this);
            return;
        }
        IsBig = true;
        _smallModel.SetActive(false);
        _bigModel.SetActive(true);

        // override controllers can't be nested, so copy the big fish clips over the shared base controller
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        _bigAnimatorOverride.GetOverrides(overrides);
        _overrideController = new AnimatorOverrideController(_bigAnimatorOverride.runtimeAnimatorController);
        _overrideController.ApplyOverrides(overrides);
        animator = _bigModel.GetComponent<Animator>();
        animator.runtimeAnimatorController = _overrideController;

        _idleVariants = _bigIdleVariants;
        _lastIdleVariant = null;
        ScheduleIdleVariant();
        _onBecomeBig?.Invoke();
    }

    Vector3 _ogScale;
    void Start()
    {
        _ogScale = transform.localScale;
        _rb = GetComponent<Rigidbody2D>();

        _overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
        animator.runtimeAnimatorController = _overrideController;
        ScheduleIdleVariant();

        if (Mouse.current == null) Debug.LogWarning("No mouse found by the Input System. Check Project Settings > Player > Active Input Handling.", this);
    }


    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.deltaTime.Sqrt());
        float speed = _rb.linearVelocity.magnitude / _swimForce;
        animator.SetFloat(SpeedParameter, speed.Sqrt());
        UpdateIdleVariant(speed);
    }

    void UpdateIdleVariant(float speed)
    {
        if (speed > _idleSpeedThreshold || animator.IsInTransition(0) || animator.GetCurrentAnimatorStateInfo(0).shortNameHash == IdleVariantState)
        {
            ScheduleIdleVariant();
            return;
        }

        _timeToIdleVariant -= Time.deltaTime;
        if (_timeToIdleVariant > 0f || _idleVariants.Count == 0) return;

        PlayRandomIdleVariant();
        ScheduleIdleVariant();
    }

    void PlayRandomIdleVariant()
    {
        int index = UnityEngine.Random.Range(0, _idleVariants.Count);

        if (_idleVariants.Count > 1 && _idleVariants[index] == _lastIdleVariant) index = (index + 1) % _idleVariants.Count;

        var clip = _idleVariants[index];
        if (clip == null) return;

        _lastIdleVariant = clip;
        if (_overrideController[_idleVariantPlaceholder] != clip) _overrideController[_idleVariantPlaceholder] = clip;
        animator.CrossFadeInFixedTime(IdleVariantState, _idleVariantFadeDuration, 0);
    }

    void ScheduleIdleVariant()
    {
        _timeToIdleVariant = UnityEngine.Random.Range(_idleVariantDelay.x, _idleVariantDelay.y);
    }

    void FixedUpdate()
	{
		if (_isDead)
        {
            _rb.gravityScale = 0f;
            return;
        }

		var mouse = Mouse.current;
        if (mouse == null) return;

        var targetRay = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
        var currentPos = _fishMouthPoint.position;
        var targetPos = targetRay.Intersect(new Plane(targetRay.direction, currentPos)).Value.With(z: currentPos.z);

        var targetVelocityRaw = targetPos - currentPos;
        var velNormalized = targetVelocityRaw.normalized;

        float swimForce = _swimForce * (IsDragging ? _draggingSwimFactor : 1f);

        float targetRotation = Mathf.Atan2(velNormalized.y, velNormalized.x) * Mathf.Rad2Deg;
        Quaternion actualTargetRotation = Mathf.Abs(targetRotation) > 90.0f ? Quaternion.Euler(0, 180.0f, -targetRotation + 180.0f) : Quaternion.Euler(0, 0, targetRotation);

        //Debug.Log($"velocity: {_rb.angularVelocity}, rb: {_rb.rotation}, transform: {transform.rotation.eulerAngles}, target: {targetRotation}");

		var distance = targetVelocityRaw.Magnitude(out var targetVelocityNormalized);
		float t = (distance < _nearDistance ? _nearDistanceFactor.Evaluate(distance / _nearDistance) : 1.0f);

		if (_rb.position.y <= seaHeight)
		{
			_rb.SteerToVelocity(transform.right.xy().normalized * t * swimForce, float.MaxValue);
		}

        transform.rotation = Quaternion.Slerp(transform.rotation, actualTargetRotation, _rotationSlerpFactor.Evaluate(Time.deltaTime) * t);
        
    }

	private void OnDrawGizmosSelected()
	{
        Gizmos.DrawRay(transform.position.With(y: seaHeight), Vector3.right*10f);
	}

    double _lastDamagedTimestamp = float.NegativeInfinity;
    [SerializeField] float _timeBetweenDamageInstances_seconds = 1.0f;
    public void DoDamage(Component culprit)
    {
        if (_isDead) return;
        double deathWindowEnd = _lastDamagedTimestamp + _timeBetweenDamageInstances_seconds;
		_lastDamagedTimestamp = Time.timeSinceLevelLoadAsDouble;
         
        Debug.Log($"Damaged by {culprit}!", this);

		if (Time.timeSinceLevelLoadAsDouble < deathWindowEnd)
        {
            DoDie();
        }
        else
        {
            DamagedEffect();
		}

    }


    bool _isDamagedEffectInProgress = false;
    [SerializeField] FadeEffect _damagedImage;
    [SerializeField] float damageEffectStart_seconds = 1f;
    [SerializeField] float damageEffectStay_seconds = 2f;
    [SerializeField] float damageEffectEnd_seconds = 1.5f;
	[SerializeField] FadeEffect _deathImage;

    [SerializeField] UnityEvent _onDamaged;
    [SerializeField] UnityEvent _onDeath;

	void DamagedEffect()
    {
        if (_isDamagedEffectInProgress) return;
        _isDamagedEffectInProgress = true;
        _onDamaged?.Invoke();
        _damagedImage.FadeIn(() => {
            this.InvokeWithDelay(() =>
            {
                _damagedImage.FadeOut(() =>
                {
                    _isDamagedEffectInProgress = false;
                }, damageEffectEnd_seconds);
            }, damageEffectStay_seconds);
        }, damageEffectStart_seconds);
    }
    bool _isDead = false;
	void DoDie()
	{
        if (_isDead) return;
        _isDead = true;
        _onDeath?.Invoke();
        _deathImage.FadeIn();
	}
}
