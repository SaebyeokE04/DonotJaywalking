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
        [SerializeField] private GameObject[] borderObstaclePrefabs; // 양옆 경계 숲 전용 (비어있으면 obstaclePrefabs[0] 통일 사용)
        [SerializeField] private int minGridX = -7;
        [SerializeField] private int maxGridX = 7;
        [SerializeField] private int borderPadding = 12; // 플레이 구역 바깥쪽 땅 끝까지 경계 숲 채우기
        [SerializeField, Range(0f, 0.7f)] private float obstacleChance = 0.25f;
        [SerializeField] private int minOpenColumns = 4;
        [SerializeField] private float obstacleYOffset = 0.5f;

        private readonly List<GameObject> spawnedObstacles = new();
        private readonly HashSet<int> blockedColumns = new();

        public bool IsBlocked(int gridX)
        {
            return gridX < minGridX || gridX > maxGridX || blockedColumns.Contains(gridX);
        }

        public override void InitLane(int rowIndex, float difficultyFactor)
        {
            InitSafeLane(rowIndex, difficultyFactor, 0, 0, null);
        }

        /// <summary>
        /// 보장 통과 경로(prevPathX ~ nextPathX)와 이전 안전지대 배치를 참고해
        /// 플레이어가 갇히는 소프트락(뒤주)을 방지하며 장애물을 배치합니다.
        /// </summary>
        public void InitSafeLane(int rowIndex, float difficultyFactor, int prevPathX, int nextPathX, SafeZoneLane prevSafeLane)
        {
            base.InitLane(rowIndex, difficultyFactor);
            CleanupLane();

            if (obstaclePrefabs == null || obstaclePrefabs.Length == 0)
                return;

            // 1) 플레이 가능 구역 바깥쪽 양옆에 경계 숲 배치 (통일된 나무로 깔끔하게!)
            for (int i = 1; i <= borderPadding; i++)
            {
                SpawnObstacleAt(minGridX - i, recordInsideGrid: false, isBorder: true);
                SpawnObstacleAt(maxGridX + i, recordInsideGrid: false, isBorder: true);
            }

            // 2) 플레이 가능 구역 내부에 랜덤 정적 장애물 배치 (소프트락 방지 규칙 적용)
            int corridorMin = Mathf.Min(prevPathX, nextPathX);
            int corridorMax = Mathf.Max(prevPathX, nextPathX);

            int totalColumns = maxGridX - minGridX + 1;
            int maxObstacles = Mathf.Max(0, totalColumns - minOpenColumns);
            int placedCount = 0;

            for (int x = minGridX; x <= maxGridX; x++)
            {
                if (placedCount >= maxObstacles) break;

                // 시작 위치(0, 0) 주변은 갇히지 않게 비워둠
                if (rowIndex >= -1 && rowIndex <= 1 && Mathf.Abs(x) <= 1)
                    continue;

                // 보장된 통과 경로(corridor)는 절대 막지 않음
                if (x >= corridorMin && x <= corridorMax)
                    continue;

                // 소프트락(뒤주) 방지 1: 이전 안전지대에서 양옆(x-1, x+1)이 이미 막힌 좁은 통로의 앞(x)을 막지 않음
                if (prevSafeLane != null && prevSafeLane.IsBlocked(x - 1) && prevSafeLane.IsBlocked(x + 1))
                    continue;

                // 소프트락(뒤주) 방지 2: 같은 줄에서 1칸짜리 좁은 틈(양옆 막힘)을 만들지 않음
                if (IsBlocked(x - 2) && !IsBlocked(x - 1))
                    continue;

                if (Random.value < obstacleChance)
                {
                    SpawnObstacleAt(x, recordInsideGrid: true, isBorder: false);
                    placedCount++;
                }
            }
        }

        private void SpawnObstacleAt(int gridX, bool recordInsideGrid, bool isBorder)
        {
            GameObject prefab;
            if (isBorder)
            {
                if (borderObstaclePrefabs != null && borderObstaclePrefabs.Length > 0)
                    prefab = borderObstaclePrefabs[Random.Range(0, borderObstaclePrefabs.Length)];
                else
                    prefab = obstaclePrefabs[0];
            }
            else
            {
                prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            }

            if (prefab == null) return;

            Vector3 pos = new Vector3(gridX, transform.position.y + obstacleYOffset, transform.position.z);
            GameObject obstacle = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefab, pos, Quaternion.identity, transform)
                : Instantiate(prefab, pos, Quaternion.identity, transform);

            spawnedObstacles.Add(obstacle);
            if (recordInsideGrid)
            {
                blockedColumns.Add(gridX);
            }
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
            blockedColumns.Clear();
        }
    }
}
