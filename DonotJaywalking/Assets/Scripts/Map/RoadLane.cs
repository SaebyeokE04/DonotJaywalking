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
        [SerializeField] private VehicleMover[] vehiclePrefabs;
        [SerializeField] private float minSpeed = 3.5f;
        [SerializeField] private float maxSpeed = 6.5f;
        [SerializeField] private float minSpawnInterval = 2.0f;
        [SerializeField] private float maxSpawnInterval = 3.8f;
        [SerializeField] private float spawnDistanceX = 14f;
        [SerializeField] private float despawnDistanceX = 16f;
        [SerializeField] private float vehicleYOffset = 0.5f;
        [SerializeField] private int initialVehicleCount = 2;

        private readonly List<VehicleMover> activeVehicles = new();

        private int laneDirection = 1;
        private float laneSpeed = 4.5f;
        private float currentMinInterval;
        private float currentMaxInterval;
        private float spawnTimer;
        private bool isActive;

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

            isActive = true;

            SpawnInitialVehicles();
            ResetTimer();
        }

        private void Update()
        {
            if (!isActive || vehiclePrefabs == null || vehiclePrefabs.Length == 0)
                return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnVehicle(GetSpawnX());
                ResetTimer();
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

        private void SpawnVehicle(float xPos)
        {
            VehicleMover prefab = vehiclePrefabs[Random.Range(0, vehiclePrefabs.Length)];
            if (prefab == null) return;

            Vector3 spawnPos = new Vector3(xPos, transform.position.y + vehicleYOffset, transform.position.z);
            VehicleMover vehicle = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefab, spawnPos, Quaternion.identity)
                : Instantiate(prefab, spawnPos, Quaternion.identity);

            vehicle.Initialize(laneSpeed, laneDirection, despawnDistanceX, HandleVehicleDespawn);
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

        public override void CleanupLane()
        {
            isActive = false;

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
