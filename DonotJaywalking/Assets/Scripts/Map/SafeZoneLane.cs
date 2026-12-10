using System.Collections.Generic;
using UnityEngine;
using DoNotJaywalking.Core;

namespace DoNotJaywalking.Map
{
    /// <summary>
    /// 인도(안전지대) 라인입니다.
    /// 정적 장애물(나무, 바리케이드 등)을 배치해 좌우 우회 이동을 유도하되,
    /// 플레이어가 갇히지 않도록 항상 최소 통로를 보장합니다.
    /// </summary>
    public class SafeZoneLane : LaneBase
    {
        [Header("Static Obstacles")]
        [SerializeField] private GameObject[] obstaclePrefabs;
        [SerializeField] private int minGridX = -7;
        [SerializeField] private int maxGridX = 7;
        [SerializeField] private int borderPadding = 3; // 플레이 구역 바깥쪽 경계 장애물 칸 수
        [SerializeField, Range(0f, 0.7f)] private float obstacleChance = 0.25f;
        [SerializeField] private int minOpenColumns = 4;
        [SerializeField] private float obstacleYOffset = 0.5f;

        private readonly List<GameObject> spawnedObstacles = new();

        public override void InitLane(int rowIndex, float difficultyFactor)
        {
            base.InitLane(rowIndex, difficultyFactor);
            CleanupLane();

            if (obstaclePrefabs == null || obstaclePrefabs.Length == 0)
                return;

            // 1) 플레이 가능 구역 바깥쪽 양옆에 경계 장애물 배치 (투명 벽 대신 시각적 경계 표시)
            for (int i = 1; i <= borderPadding; i++)
            {
                SpawnObstacleAt(minGridX - i);
                SpawnObstacleAt(maxGridX + i);
            }

            // 2) 플레이 가능 구역 내부에 랜덤 정적 장애물 배치
            int totalColumns = maxGridX - minGridX + 1;
            int maxObstacles = Mathf.Max(0, totalColumns - minOpenColumns);
            int placedCount = 0;

            for (int x = minGridX; x <= maxGridX; x++)
            {
                if (placedCount >= maxObstacles) break;

                // 플레이어 시작 위치(0, 0) 주변은 갇히지 않게 비워둠
                if (rowIndex >= -1 && rowIndex <= 1 && Mathf.Abs(x) <= 1)
                    continue;

                if (Random.value < obstacleChance)
                {
                    SpawnObstacleAt(x);
                    placedCount++;
                }
            }
        }

        private void SpawnObstacleAt(int gridX)
        {
            GameObject prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            if (prefab == null) return;

            Vector3 pos = new Vector3(gridX, transform.position.y + obstacleYOffset, transform.position.z);
            GameObject obstacle = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefab, pos, Quaternion.identity, transform)
                : Instantiate(prefab, pos, Quaternion.identity, transform);

            spawnedObstacles.Add(obstacle);
        }

        public override void CleanupLane()
        {
            for (int i = 0; i < spawnedObstacles.Count; i++)
            {
                GameObject obj = spawnedObstacles[i];
                if (obj == null) continue;

                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(obj);
                else
                    Destroy(obj);
            }

            spawnedObstacles.Clear();
        }
    }
}
