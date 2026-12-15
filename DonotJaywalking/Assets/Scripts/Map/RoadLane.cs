using System.Collections.Generic;
using UnityEngine;
using DoNotJaywalking.Core;
using DoNotJaywalking.Obstacle;

namespace DoNotJaywalking.Map
{
    /// <summary>
    /// 일반/고속 차도 라인입니다.
    /// 오브젝트 풀에서 차량을 꺼내 주행시키고, 라인이 회수될 때 주행 중인 차량도 함께 반납합니다.
    /// </summary>
    public class RoadLane : LaneBase
    {
        [Header("Vehicle Settings")]
        [SerializeField] protected VehicleMover[] vehiclePrefabs;
        [SerializeField] protected VehicleMover policeCarPrefab;
        [SerializeField] protected float minSpeed = 3.5f;
        [SerializeField] protected float maxSpeed = 6.5f;
        [SerializeField] protected float minSpawnInterval = 2.0f;
        [SerializeField] protected float maxSpawnInterval = 3.8f;
        [SerializeField] protected float spawnDistanceX = 14f;
        [SerializeField] protected float despawnDistanceX = 16f;
        [SerializeField] protected float vehicleYOffset = 0.5f;
        [SerializeField] protected int initialVehicleCount = 2;
        [SerializeField] protected float minVehicleGap = 0.65f; // 앞차와 겹치지 않도록 유지할 최소 안전거리
        [SerializeField] protected float maxPoliceSpeed = 16.5f; // 후반 수배 5단계에서도 반응 가능한 경찰차 최대 속도 상한

        [Header("Collectibles (옵션 C: 코인 · 피버 · 수배 면제 아이템)")]
        [SerializeField] protected CollectibleItem coinPrefab;
        [SerializeField] protected CollectibleItem feverPrefab;
        [SerializeField] protected CollectibleItem clearWantedPrefab;
        [SerializeField, Range(0f, 1f)] protected float coinSpawnChance = 0.35f;
        [SerializeField, Range(0f, 1f)] protected float feverSpawnChance = 0.025f;
        [SerializeField, Range(0f, 1f)] protected float clearWantedSpawnChance = 0.04f;
        [SerializeField] protected int itemMinGridX = -6;
        [SerializeField] protected int itemMaxGridX = 6;
        [SerializeField] protected float itemYOffset = 0.55f;

        protected readonly List<VehicleMover> activeVehicles = new();
        protected readonly List<CollectibleItem> activeItems = new();

        protected int laneDirection = 1;
        protected float laneSpeed = 4.5f;
        protected float currentMinInterval;
        protected float currentMaxInterval;
        protected float spawnTimer;
        protected bool isActive;
        protected bool isPoliceLane;
        private int lastWantedLevel;

        protected virtual bool CanSpawnNow => isActive;
        protected virtual bool AllowPoliceSpawn => true;

        private void OnEnable()
        {
            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
                WantedManager.Instance.OnWantedChanged += HandleWantedChanged;
            }
        }

        private void OnDisable()
        {
            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
            }
        }

        private void HandleWantedChanged(int newLevel, int maxLevel)
        {
            if (!isActive || !AllowPoliceSpawn || policeCarPrefab == null || WantedManager.Instance == null)
                return;

            // 수배 단계가 올라간 순간, 이미 앞에 깔려 있던 차선들도 즉시 확률을 다시 굴려 경찰차 출동!
            if (newLevel > lastWantedLevel && !isPoliceLane)
            {
                if (Random.value < WantedManager.Instance.PoliceSpawnChance)
                {
                    isPoliceLane = true;
                }
            }
            else if (newLevel <= 0)
            {
                isPoliceLane = false;
            }

            lastWantedLevel = newLevel;
        }

        public override void InitLane(int rowIndex, float difficultyFactor)
        {
            base.InitLane(rowIndex, difficultyFactor);
            CleanupLane();

            laneType = LaneType.Road;
            laneDirection = Random.value < 0.5f ? 1 : -1;

            // 진행 거리에 비례해 속도는 빨라지고 스폰 간격은 조금씩 짧아짐
            float speedMultiplier = 1f + difficultyFactor * 0.6f;
            float intervalMultiplier = Mathf.Lerp(1f, 0.65f, Mathf.Clamp01(difficultyFactor));

            laneSpeed = Random.Range(minSpeed, maxSpeed) * speedMultiplier;
            currentMinInterval = Mathf.Max(0.9f, minSpawnInterval * intervalMultiplier);
            currentMaxInterval = Mathf.Max(currentMinInterval + 0.4f, maxSpawnInterval * intervalMultiplier);

            // 수배 단계 확률에 따라 이 차선 자체를 '경찰 단속 전용 차선'으로 지정
            lastWantedLevel = WantedManager.Instance != null ? WantedManager.Instance.WantedLevel : 0;
            isPoliceLane = AllowPoliceSpawn &&
                           policeCarPrefab != null &&
                           WantedManager.Instance != null &&
                           Random.value < WantedManager.Instance.PoliceSpawnChance;

            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
                WantedManager.Instance.OnWantedChanged += HandleWantedChanged;
            }

            isActive = true;

            SpawnInitialVehicles();
            SpawnLaneItems();
            ResetTimer();
        }

        protected virtual void Update()
        {
            if (isActive)
            {
                PreventVehicleOverlap();
            }

            if (!CanSpawnNow || vehiclePrefabs == null || vehiclePrefabs.Length == 0)
                return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnVehicle(GetSpawnX());
                ResetTimer();
            }
        }

        /// <summary>
        /// 같은 차선에서 빠른 차량(경찰차 등)이 앞의 느린 차나 정차 중인 차를
        /// 뚫고 지나가지 않도록 앞차와의 거리를 유지합니다.
        /// </summary>
        protected void PreventVehicleOverlap()
        {
            for (int i = 0; i < activeVehicles.Count; i++)
            {
                VehicleMover behind = activeVehicles[i];
                if (behind == null || !behind.gameObject.activeSelf) continue;

                bool blockedByFront = false;

                for (int j = 0; j < activeVehicles.Count; j++)
                {
                    if (i == j) continue;
                    VehicleMover ahead = activeVehicles[j];
                    if (ahead == null || !ahead.gameObject.activeSelf) continue;

                    float forwardDelta = (ahead.transform.position.x - behind.transform.position.x) * laneDirection;
                    if (forwardDelta <= 0f) continue;

                    float minCenterDist = behind.GetHalfLengthX() + ahead.GetHalfLengthX() + minVehicleGap;
                    if (forwardDelta <= minCenterDist)
                    {
                        if (ahead.IsStopped)
                        {
                            blockedByFront = true;
                        }
                        else if (behind.Speed > ahead.Speed)
                        {
                            behind.SetSpeed(ahead.Speed);
                        }
                    }
                }

                behind.SetBlockedByAhead(blockedByFront);
            }
        }

        private void SpawnInitialVehicles()
        {
            if (vehiclePrefabs == null || vehiclePrefabs.Length == 0 || initialVehicleCount <= 0)
                return;

            float span = spawnDistanceX * 2f;
            float spacing = span / initialVehicleCount;

            for (int i = 0; i < initialVehicleCount; i++)
            {
                float xPos = -spawnDistanceX + spacing * (i + 0.5f) + Random.Range(-1.5f, 1.5f);
                SpawnVehicle(xPos);
            }
        }

        protected void SpawnVehicle(float xPos)
        {
            VehicleMover prefab = vehiclePrefabs[Random.Range(0, vehiclePrefabs.Length)];
            float speedToUse = laneSpeed;

            if (isPoliceLane && policeCarPrefab != null && WantedManager.Instance != null)
            {
                prefab = policeCarPrefab;
                speedToUse = Mathf.Min(maxPoliceSpeed, laneSpeed * WantedManager.Instance.PoliceSpeedMultiplier);
            }

            if (prefab == null) return;

            Vector3 spawnPos = new Vector3(xPos, transform.position.y + vehicleYOffset, transform.position.z);
            VehicleMover vehicle = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefab, spawnPos, Quaternion.identity)
                : Instantiate(prefab, spawnPos, Quaternion.identity);

            vehicle.Initialize(speedToUse, laneDirection, despawnDistanceX, HandleVehicleDespawn);
            activeVehicles.Add(vehicle);
        }

        private void HandleVehicleDespawn(VehicleMover vehicle)
        {
            activeVehicles.Remove(vehicle);

            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(vehicle.gameObject);
            else if (vehicle != null)
                Destroy(vehicle.gameObject);
        }

        protected void SpawnLaneItems()
        {
            // 피버 -> 수배 면제 -> 코인 순으로 확률 체크 (차선당 최대 1개)
            CollectibleItem prefabToSpawn = null;
            if (feverPrefab != null && Random.value < feverSpawnChance)
            {
                prefabToSpawn = feverPrefab;
            }
            else if (clearWantedPrefab != null && Random.value < clearWantedSpawnChance)
            {
                prefabToSpawn = clearWantedPrefab;
            }
            else if (coinPrefab != null && Random.value < coinSpawnChance)
            {
                prefabToSpawn = coinPrefab;
            }

            if (prefabToSpawn == null) return;

            int gridX = Random.Range(itemMinGridX, itemMaxGridX + 1);
            float spawnY = transform.position.y + itemYOffset;
            Vector3 spawnPos = new Vector3(gridX, spawnY, transform.position.z);

            CollectibleItem item = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefabToSpawn, spawnPos, Quaternion.identity)
                : Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);

            item.Initialize(spawnY, HandleItemDespawn);
            activeItems.Add(item);
        }

        private void HandleItemDespawn(CollectibleItem item)
        {
            activeItems.Remove(item);

            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(item.gameObject);
            else if (item != null)
                Destroy(item.gameObject);
        }

        public override void CleanupLane()
        {
            isActive = false;
            isPoliceLane = false;

            for (int i = activeVehicles.Count - 1; i >= 0; i--)
            {
                VehicleMover vehicle = activeVehicles[i];
                if (vehicle == null) continue;

                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(vehicle.gameObject);
                else
                    Destroy(vehicle.gameObject);
            }

            activeVehicles.Clear();

            for (int i = activeItems.Count - 1; i >= 0; i--)
            {
                CollectibleItem item = activeItems[i];
                if (item == null) continue;

                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(item.gameObject);
                else
                    Destroy(item.gameObject);
            }

            activeItems.Clear();
        }

        private float GetSpawnX()
        {
            return laneDirection >= 0 ? -spawnDistanceX : spawnDistanceX;
        }

        private void ResetTimer()
        {
            spawnTimer = Random.Range(currentMinInterval, currentMaxInterval);
        }
    }
}
