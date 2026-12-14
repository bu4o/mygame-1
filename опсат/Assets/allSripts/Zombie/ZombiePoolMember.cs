
using UnityEngine;

public class ZombiePoolMember : MonoBehaviour
{
    private ZombieSpawner owner;

    public GameObject OriginalPrefab { get; private set; }

    public int ActiveIndex { get; private set; } = -1;

    public void Initialize(
        ZombieSpawner spawner,
        GameObject prefab)
    {
        owner = spawner;
        OriginalPrefab = prefab;
        ActiveIndex = -1;
    }

    public void Register(int index)
    {
        ActiveIndex = index;
    }

    public void Unregister()
    {
        ActiveIndex = -1;
    }

    public void ReturnToPool()
    {
        if (ActiveIndex < 0)
            return;

        if (owner != null)
            owner.ReturnToPool(this);
        else
            Destroy(gameObject);
    }
}
