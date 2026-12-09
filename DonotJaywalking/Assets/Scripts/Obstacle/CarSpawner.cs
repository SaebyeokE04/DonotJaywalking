using UnityEngine;

namespace DoNotJaywalking.Obstacle
{
    /// <summary>
    /// 단일 차선에서 일정 간격으로 차량을 생성하는 Day 1 테스트용 스포너입니다.
    /// (Day 2에서 무한 맵 타일과 오브젝트 풀링으로 확장 예정)
    /// </summary>
    public class CarSpawner : MonoBehaviour
    {
        [Header("Vehicle Prefab")]
        [SerializeField] private VehicleMover vehiclePrefab;

        [Header("Lane Settings")]
        [SerializeField] private int direction = 1; // +1: 왼->오, -1: 오->왼
        [SerializeField] private float vehicleSpeed = 4.5f;
        [SerializeField] private float minSpawnInterval = 2.0f;
        [SerializeField] private float maxSpawnInterval = 3.8f;
        [SerializeField] private float spawnDistanceX = 14f;
        [SerializeField] private float despawnDistanceX = 16f;
        [SerializeField] private int initialVehicleCount = 2;

        private float spawnTimer;

        private void Start()
        {
            if (vehiclePrefab == null)
            {
                Debug.LogWarning($"[CarSpawner] {name}에 vehiclePrefab이 연결되지 않았습니다.");
                return;
            }

            SpawnInitialVehicles();
            ResetTimer();
        }

        private void Update()
        {
            if (vehiclePrefab == null) return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnVehicle(GetSpawnX());
                ResetTimer();
            }
        }

        private void SpawnInitialVehicles()
        {
            if (initialVehicleCount <= 0) return;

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
            Vector3 spawnPos = new Vector3(xPos, transform.position.y, transform.position.z);
            VehicleMover vehicle = Instantiate(vehiclePrefab, spawnPos, Quaternion.identity);
            vehicle.Initialize(vehicleSpeed, direction, despawnDistanceX);
        }

        private float GetSpawnX()
        {
            return direction >= 0 ? -spawnDistanceX : spawnDistanceX;
        }

        private void ResetTimer()
        {
            spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
        }
    }
}
