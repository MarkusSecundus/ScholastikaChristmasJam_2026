using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;

public class HookController : MonoBehaviour
{

    public static AnchoredJoint2D AddJointedObject(AnchoredJoint2D prototype, Transform containerObject, Rigidbody2D chainParent, Vector3 pos)
	{
		var newObj = prototype.InstantiatePrototype(containerObject, pos);
		newObj.connectedBody = chainParent;
        return newObj;
	}

    public static (Rigidbody2D LastBody, Vector3 LastPosition) SpawnChain(AnchoredJoint2D prototype, int count, Transform containerObject, Rigidbody2D chainRoot, Vector3 basePos, Vector3 offset)
    {
        Rigidbody2D chainParent = chainRoot;
        Vector3 currentPos = basePos;
        for(int t = 0; t < count; ++t, currentPos += offset)
        {
            chainParent = AddJointedObject(prototype, containerObject, chainParent, currentPos).GetComponent<Rigidbody2D>();
		}
        return (chainParent, currentPos);
    }

    public static IEnumerable<AnchoredJoint2D> GetJointedChain(AnchoredJoint2D end)
    {
        for(AnchoredJoint2D current = end; ; )
		{
			yield return current;
			AnchoredJoint2D next = current.connectedBody?.GetComponent<AnchoredJoint2D>();
            if (!next) yield break;
            current = next;
        }
    }

    [System.Serializable] struct ChainConfig
	{
		[SerializeField] public AnchoredJoint2D Prototype;
		[SerializeField] public Interval<int> SegmentCount;
		[SerializeField] public Transform ContainerObject;
		[SerializeField] public Rigidbody2D ChainRoot;
		[SerializeField] public Transform ChainRootPosition;
		[SerializeField] public Transform ConnectionPoint;
		[SerializeField] public AnchoredJoint2D[] EndObjectPrototypes;
	}
    [SerializeField] ChainConfig Chain;

    [System.Serializable] struct PullOutAnimationConfig
    {
        [SerializeField] public float Speed_SegmentsPerSecond;
    }
    [SerializeField] PullOutAnimationConfig PullOut;


    AnchoredJoint2D _lastSegment;
    AnchoredJoint2D _tip;

    void Start()
    {
        var (end, endPos) = SpawnChain(Chain.Prototype, RandomHelpers.Rand.Next(Chain.SegmentCount), Chain.ContainerObject, Chain.ChainRoot, Chain.ChainRootPosition.position, Chain.ConnectionPoint.transform.position - Chain.Prototype.transform.position);
        _lastSegment = end.GetComponent<AnchoredJoint2D>();
        var endHook = Chain.EndObjectPrototypes.Choice(RandomHelpers.Rand);
		_tip = AddJointedObject(endHook, Chain.ContainerObject, end, endPos);
    }

    bool _isPullingOut = false;
    public bool IsPullingOut => _isPullingOut;
    public Rigidbody2D ChainRoot => Chain.ChainRoot;
    public Transform ChainRootPosition => Chain.ChainRootPosition;
    public void DoPullOut() => DoPullOut(() => { });
    public void DoPullOut(System.Action onFinished)
    {
        if (_isPullingOut) { Debug.LogWarning("Pulling out more than once!", this); return; }

        StartCoroutine(impl());
        IEnumerator impl()
		{
			var segments = GetJointedChain(_lastSegment).Reverse().ToArray();
            
			foreach(var segment in segments)
            {
                segment.connectedBody = Chain.ChainRoot;
                segment.autoConfigureConnectedAnchor = false;
                segment.connectedAnchor = Chain.ChainRoot.transform.GlobalToLocal(Chain.ChainRootPosition.position); // TODO: figure out why this has to be here!!!

                var segmentScript = segment.GetComponent<HookSegment>();
                for(float progress = 0; progress <= 1.0f; progress += PullOut.Speed_SegmentsPerSecond * Time.deltaTime)
				{
                    segmentScript.SetTotalProgress(progress);
					yield return null;
				}
                Destroy(segment.gameObject);
            }
            _tip.connectedBody = Chain.ChainRoot;
            onFinished?.Invoke();
        }
    }


}
