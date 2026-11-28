using UnityEngine;

public class HookSegment : MonoBehaviour
{
	[SerializeField] SpriteMask mask;

	[SerializeField] Vector3 topStartPos;
	[SerializeField] Vector3 topStartScale;
	[SerializeField] Vector3 hiddenPos;
	[SerializeField] Vector3 hiddenScale;


	AnchoredJoint2D _joint;
	Vector2 _ogAnchor;
	Vector2 _ogConnectedAnchor;

	public void SetHiddenProgress(float progress)
	{
		mask.gameObject.SetActive(true);
		mask.transform.localPosition = Vector3.Lerp(topStartPos, hiddenPos, progress);
		mask.transform.localScale = Vector3.Lerp(topStartScale, hiddenScale, progress);
	}

	public void SetJointAnchorProgress(float progress)
	{
		_joint.connectedAnchor = Vector2.Lerp(_ogConnectedAnchor, _ogAnchor, progress);
	}

	public void SetTotalProgress(float progress)
	{
		SetJointAnchorProgress(progress);
		SetHiddenProgress(progress);
	}

	private void Start()
	{
		_joint = GetComponent<AnchoredJoint2D>();
		_ogAnchor = _joint.anchor;
		_ogConnectedAnchor = _joint.connectedAnchor;
		SetHiddenProgress(0f);
	}
}
