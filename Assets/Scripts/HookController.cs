using MarkusSecundus.Utils.Extensions;
using Unity.VisualScripting;
using UnityEngine;

public class HookController : MonoBehaviour
{

    public static Joint2D AddJointedObject(Joint2D prototype, Transform containerObject, Rigidbody2D chainParent, Vector3 pos)
	{
		var newObj = prototype.InstantiatePrototype(containerObject, pos);
		newObj.connectedBody = chainParent;
        return newObj;
	}

    public static (Rigidbody2D LastBody, Vector3 LastPosition) SpawnChain(Joint2D prototype, int count, Transform containerObject, Rigidbody2D chainRoot, Vector3 basePos, Vector3 offset)
    {
        Rigidbody2D chainParent = chainRoot;
        Vector3 currentPos = basePos;
        for(int t = 0; t < count; ++t, currentPos += offset)
        {
            chainParent = AddJointedObject(prototype, containerObject, chainParent, currentPos).GetComponent<Rigidbody2D>();
		}
        return (chainParent, currentPos);
    }

    [System.Serializable] struct ChainConfig
	{
		[SerializeField] public Joint2D Prototype;
		[SerializeField] public int Count;
		[SerializeField] public Transform ContainerObject;
		[SerializeField] public Rigidbody2D ChainRoot;
		[SerializeField] public Transform ConnectionPoint;
		[SerializeField] public Joint2D EndObjectPrototype;
	}
    [SerializeField] ChainConfig Chain;

    void Start()
    {
        var (end, endPos) = SpawnChain(Chain.Prototype, Chain.Count, Chain.ContainerObject, Chain.ChainRoot, Chain.ChainRoot.position, Chain.ConnectionPoint.transform.position - Chain.Prototype.transform.position);
        AddJointedObject(Chain.EndObjectPrototype, Chain.ContainerObject, end, endPos);
    }

    void Update()
    {
        
    }
}
