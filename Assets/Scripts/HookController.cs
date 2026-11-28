using MarkusSecundus.Utils.Extensions;
using Unity.VisualScripting;
using UnityEngine;

public class HookController : MonoBehaviour
{

    public static Joint2D AddJointedObject(Joint2D prototype, Transform containerObject, Rigidbody2D chainParent, Vector3 pos)
	{
		var newObj = prototype.gameObject.InstantiateWithTransform().GetComponent<Joint2D>();
		newObj.transform.SetParent(containerObject);
		newObj.transform.position = pos;
		newObj.connectedBody = chainParent;
		newObj.gameObject.SetActive(true);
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

    [SerializeField] Joint2D prototype;
    [SerializeField] int count;
    [SerializeField] Transform containerObject;
    [SerializeField] Rigidbody2D chainRoot;
    [SerializeField] Transform connectionPoint;
    [SerializeField] Joint2D endObjectPrototype;

    void Start()
    {
        var (end, endPos) = SpawnChain(prototype, count, containerObject, chainRoot, chainRoot.position, connectionPoint.transform.position - prototype.transform.position);
        AddJointedObject(endObjectPrototype, containerObject, end, endPos);
    }

    void Update()
    {
        
    }
}
