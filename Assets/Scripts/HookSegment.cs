using MarkusSecundus.Utils.Extensions;
using UnityEngine;

public class HookSegment : MonoBehaviour
{
	[SerializeField] SpriteMask mask;

	[SerializeField] Vector3 topStartPos;
	[SerializeField] Vector3 topStartScale;
	[SerializeField] Vector3 hiddenPos;
	[SerializeField] Vector3 hiddenScale;
	[SerializeField] Transform connectPoint;


	AnchoredJoint2D _joint;
	Vector2 _ogAnchorOnConnectedBody;
	Vector2 _ogAnchor => Vector2.zero;//_joint.transform.GlobalToLocal(_joint.connectedBody.transform.LocalToGlobal(_ogAnchorOnConnectedBody));
	Vector2 _ogConnectedAnchor;

	public void SetHiddenProgress(float progress)
	{
		mask.gameObject.SetActive(progress > 0);
		mask.transform.localPosition = Vector3.Lerp(topStartPos, hiddenPos, progress);
		mask.transform.localScale = Vector3.Lerp(topStartScale, hiddenScale, progress);
	}

	public void SetJointAnchorProgress(float progress)
	{
		_joint.autoConfigureConnectedAnchor = false;
		//var ogConnectedPositionWorldspace = _joint.connectedBody.transform.LocalToGlobal(_ogConnectedAnchor);
		//var anchorWorldspace = transform.LocalToGlobal(_ogAnchor);
		//var targetPosition = _joint.connectedBody.transform.GlobalToLocal(connectPoint.position);
		//_joint.connectedAnchor = Vector2.Lerp(_ogConnectedAnchor, targetPosition, progress);
		//Debug.Log($"{_ogConnectedAnchor} -> {targetPosition} ({_joint.connectedAnchor})", this);
		

		_joint.anchor = Vector2.Lerp(_ogAnchor, connectPoint.localPosition, progress);
	}

	public void SetTotalProgress(float progress)
	{
		SetJointAnchorProgress(progress);
		SetHiddenProgress(progress);
	}

	private void Start()
	{
		_joint = GetComponent<AnchoredJoint2D>();
		//_ogAnchor = _joint.anchor;
		_ogConnectedAnchor = _joint.connectedAnchor;
		_ogAnchorOnConnectedBody = _joint.connectedBody.transform.GlobalToLocal(_joint.transform.LocalToGlobal(_joint.anchor));
		SetHiddenProgress(0f);
	}
}
