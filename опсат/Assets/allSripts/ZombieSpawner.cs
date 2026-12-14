using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class ZombieSpawner : MonoBehaviour
{
    [System.Serializable]
    public class ZombieEntry
    {
        public GameObject prefab;
        [Min(0f)] public float spawnChance = 50f;
        [Min(1)] public int unlockWave = 1;
    }

    [Header("PLAYER")]
    public Transform player;

    [Header("ZOMBIE TYPES")]
    public ZombieEntry[] zombieEntries;

    [Header("SPAWN POSITION")]
    [Min(1f)] public float minSpawnRadius = 12f;
    [Min(1f)] public float maxSpawnRadius = 25f;
    [Min(1)] public int spawnAttempts = 5;
    public LayerMask groundLayer;
    [Min(1f)] public float rayStartHeight = 20f;
    [Min(1f)] public float rayDistance = 60f;
    [Range(0f, 89f)] public float maxGroundSlope = 45f;
    [Min(1f)] public float maxGroundHeightDifference = 15f;
    [Min(0.1f)] public float spawnCheckRadius = 0.4f;
    [Min(0.5f)] public float spawnCheckHeight = 1.8f;
    [Min(0f)] public float spawnSurfaceOffset = 0.05f;

    [Header("WAVES")]
    [Min(1)] public int baseZombiesPerWave = 15;
    [Min(0)] public int zombiesAddedPerWave = 5;
    [Tooltip("0 = без лимита")]
    [Min(0)] public int maxZombiesPerWave = 0;

    [Header("PACKS")]
    [Min(1)] public int minPackSize = 3;
    [Min(1)] public int maxPackSize = 5;
    [Min(0)] public int packSizeAddedPerWave = 1;
    [Min(0.1f)] public float minPackInterval = 3f;
    [Min(0.1f)] public float maxPackInterval = 6f;

    [Header("REST")]
    [Min(1)] public int restEveryWaves = 3;
    [Min(0f)] public float restDuration = 60f;

    [Header("OPTIMIZATION")]
    [Min(1)] public int maxSpawnPerFrame = 3;
    [Min(0.1f)] public float failedSpawnRetry = 1f;
    [Min(0)] public int prewarmPerPrefab = 5;
    [Min(0.5f)] public float cleanupInterval = 3f;

    [Header("CURRENT STATE")]
    public int currentWave;
    public int zombiesThisWave;
    public int zombiesSpawned;
    public int aliveZombies;
    public bool isResting;

    public System.Action<int> OnWaveStart;
    public System.Action OnRestStart;
    public System.Action OnRestEnd;

    private readonly Dictionary<GameObject, Stack<GameObject>> pools = new Dictionary<GameObject, Stack<GameObject>>();
    private readonly List<ZombiePoolMember> activeZombies = new List<ZombiePoolMember>(256);
    private readonly List<ZombieEntry> availableEntries = new List<ZombieEntry>();

    private Transform container;   // зомби живут здесь, а не под спавнером
    private float totalWeight;
    private Coroutine waveCoroutine;

    private void OnValidate()
    {
        maxSpawnRadius = Mathf.Max(minSpawnRadius, maxSpawnRadius);
        maxPackSize = Mathf.Max(minPackSize, maxPackSize);
        maxPackInterval = Mathf.Max(minPackInterval, maxPackInterval);
    }

    private void Start()
    {
        // Статичный контейнер в корне сцены: не двигается вместе с игроком/спавнером.
        container = new GameObject("ZombieContainer").transform;

        Prewarm();

        waveCoroutine = StartCoroutine(WaveLoop());
        StartCoroutine(CleanupLoop());
    }

    // =====================================
    // ВОЛНЫ
    // =====================================

    private IEnumerator WaveLoop()
    {
        while (true)
        {
            currentWave++;

            if (currentWave > 1 && (currentWave - 1) % restEveryWaves == 0)
            {
                isResting = true;
                OnRestStart?.Invoke();
                yield return new WaitForSeconds(restDuration);
                isResting = false;
                OnRestEnd?.Invoke();
            }

            zombiesThisWave = CalculateWaveSize();
            zombiesSpawned = 0;
            BuildAvailableEntries();

            OnWaveStart?.Invoke(currentWave);

            while (zombiesSpawned < zombiesThisWave)
            {
                if (player == null || availableEntries.Count == 0)
                {
                    yield return new WaitForSeconds(failedSpawnRetry);
                    continue;
                }

                int bonus = (currentWave - 1) * packSizeAddedPerWave;
                int packSize = Random.Range(minPackSize + bonus, maxPackSize + bonus + 1);
                int toSpawn = Mathf.Min(packSize, zombiesThisWave - zombiesSpawned);

                while (toSpawn > 0)
                {
                    int spawnedThisFrame = 0;

                    while (spawnedThisFrame < maxSpawnPerFrame && toSpawn > 0 && SpawnZombie())
                    {
                        toSpawn--;
                        zombiesSpawned++;
                        spawnedThisFrame++;
                    }

                    if (toSpawn > 0)
                    {
                        // Если что-то заспавнили — продолжаем в следующем кадре,
                        // если нет подходящей позиции — ждём перед повтором.
                        if (spawnedThisFrame > 0)
                            yield return null;
                        else
                            yield return new WaitForSeconds(failedSpawnRetry);
                    }
                }

                yield return new WaitForSeconds(Random.Range(minPackInterval, maxPackInterval));
            }
        }
    }

    private int CalculateWaveSize()
    {
        long count = baseZombiesPerWave + (long)(currentWave - 1) * zombiesAddedPerWave;

        if (maxZombiesPerWave > 0)
            count = System.Math.Min(count, maxZombiesPerWave);

        return (int)System.Math.Min(System.Math.Max(1L, count), int.MaxValue);
    }

    // =====================================
    // ТИПЫ ЗОМБИ
    // =====================================

    private void BuildAvailableEntries()
    {
        availableEntries.Clear();
        totalWeight = 0f;

        foreach (ZombieEntry e in zombieEntries)
        {
            if (e == null || e.prefab == null || e.spawnChance <= 0f || currentWave < e.unlockWave)
                continue;

            availableEntries.Add(e);
            totalWeight += e.spawnChance;
        }
    }

    private GameObject GetRandomPrefab()
    {
        float roll = Random.value * totalWeight;

        foreach (ZombieEntry e in availableEntries)
        {
            roll -= e.spawnChance;
            if (roll <= 0f)
                return e.prefab;
        }

        return availableEntries[availableEntries.Count - 1].prefab;
    }

    // =====================================
    // СПАВН
    // =====================================

    private bool SpawnZombie()
    {
        if (player == null || availableEntries.Count == 0)
            return false;

        if (!TryGetSpawnPosition(out Vector3 position))
            return false;

        GameObject prefab = GetRandomPrefab();
        GameObject zombie = GetFromPool(prefab);

        // ВАЖНО: отвязываем от спавнера, иначе зомби едут вместе с ним.
        zombie.transform.SetParent(container);

        // CharacterController может откатить позицию — выключаем на время телепорта.
        CharacterController cc = zombie.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        zombie.transform.SetPositionAndRotation(
            position,
            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
        );

        if (cc != null) cc.enabled = true;

        Rigidbody rb = zombie.GetComponent<Rigidbody>();
        if (rb != null)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
#endif
            rb.angularVelocity = Vector3.zero;
        }

        ZombiePoolMember member = zombie.GetComponent<ZombiePoolMember>();
        member.Register(activeZombies.Count);
        activeZombies.Add(member);

        zombie.SetActive(true);
        Physics.SyncTransforms();

        aliveZombies = activeZombies.Count;
        return true;
    }

    private bool TryGetSpawnPosition(out Vector3 position)
    {
        position = default;

        Vector3 center = player.position;
        int blockerMask = ~groundLayer.value; // землю при проверке места не учитываем

        for (int i = 0; i < spawnAttempts; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float radius = Random.Range(minSpawnRadius, maxSpawnRadius);

            Vector3 origin = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            origin.y = center.y + rayStartHeight;

            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayDistance,
                                 groundLayer, QueryTriggerInteraction.Ignore))
                continue;

            // Реальная горизонтальная дистанция до точки на земле.
            Vector3 flat = hit.point - center;
            flat.y = 0f;
            float dist = flat.magnitude;

            if (dist < minSpawnRadius || dist > maxSpawnRadius)
                continue;

            if (Vector3.Angle(hit.normal, Vector3.up) > maxGroundSlope)
                continue;

            if (Mathf.Abs(hit.point.y - center.y) > maxGroundHeightDifference)
                continue;

            Vector3 candidate = hit.point + Vector3.up * spawnSurfaceOffset;

            float height = Mathf.Max(spawnCheckHeight, spawnCheckRadius * 2f);
            Vector3 bottom = candidate + Vector3.up * spawnCheckRadius;
            Vector3 top = candidate + Vector3.up * (height - spawnCheckRadius);

            if (Physics.CheckCapsule(bottom, top, spawnCheckRadius, blockerMask,
                                     QueryTriggerInteraction.Ignore))
                continue;

            position = candidate;
            return true;
        }

        return false;
    }

    // =====================================
    // ПУЛ
    // =====================================

    private void Prewarm()
    {
        if (zombieEntries == null) return;

        foreach (ZombieEntry e in zombieEntries)
        {
            if (e == null || e.prefab == null || pools.ContainsKey(e.prefab))
                continue;

            pools[e.prefab] = new Stack<GameObject>();

            for (int i = 0; i < prewarmPerPrefab; i++)
            {
                GameObject obj = CreateZombie(e.prefab);
                obj.SetActive(false);
                pools[e.prefab].Push(obj);
            }
        }
    }

    private GameObject CreateZombie(GameObject prefab)
    {
        GameObject obj = Instantiate(prefab, container);

        ZombiePoolMember member = obj.GetComponent<ZombiePoolMember>();
        if (member == null)
            member = obj.AddComponent<ZombiePoolMember>();

        member.Initialize(this, prefab);
        return obj;
    }

    private GameObject GetFromPool(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Stack<GameObject> pool))
        {
            pool = new Stack<GameObject>();
            pools[prefab] = pool;
        }

        while (pool.Count > 0)
        {
            GameObject obj = pool.Pop();
            if (obj != null)
                return obj;
        }

        GameObject created = CreateZombie(prefab);
        created.SetActive(false);
        return created;
    }

    public void ReturnToPool(ZombiePoolMember member)
    {
        if (member == null) return;

        int index = member.ActiveIndex;

        if (index < 0 || index >= activeZombies.Count || activeZombies[index] != member)
            return;

        RemoveActiveAt(index);
        member.Unregister();

        GameObject zombie = member.gameObject;
        zombie.SetActive(false);
        zombie.transform.SetParent(container);

        if (member.OriginalPrefab != null && pools.TryGetValue(member.OriginalPrefab, out Stack<GameObject> pool))
            pool.Push(zombie);
        else
            Destroy(zombie);

        aliveZombies = activeZombies.Count;
    }

    // Удаление из списка за O(1): последний элемент встаёт на место удалённого.
    private void RemoveActiveAt(int index)
    {
        int last = activeZombies.Count - 1;

        if (index != last)
        {
            ZombiePoolMember moved = activeZombies[last];
            activeZombies[index] = moved;
            if (moved != null) moved.Register(index);
        }

        activeZombies.RemoveAt(last);
    }

    // Убирает из списка зомби, уничтоженные через Destroy.
    private IEnumerator CleanupLoop()
    {
        WaitForSeconds wait = new WaitForSeconds(cleanupInterval);

        while (true)
        {
            yield return wait;

            for (int i = activeZombies.Count - 1; i >= 0; i--)
            {
                if (activeZombies[i] == null)
                    RemoveActiveAt(i);
            }

            aliveZombies = activeZombies.Count;
        }
    }

    // =====================================
    // ПУБЛИЧНЫЕ МЕТОДЫ
    // =====================================

    public int GetWave() => currentWave;
    public bool IsResting() => isResting;
    public int GetAliveCount() => activeZombies.Count;

    public void StopSpawning()
    {
        if (waveCoroutine != null)
        {
            StopCoroutine(waveCoroutine);
            waveCoroutine = null;
        }
    }

    public void StartSpawning()
    {
        if (waveCoroutine == null)
            waveCoroutine = StartCoroutine(WaveLoop());
    }

    // =====================================
    // GIZMOS
    // =====================================

    private void OnDrawGizmosSelected()
    {
        if (player == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(player.position, minSpawnRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(player.position, maxSpawnRadius);
    }
}