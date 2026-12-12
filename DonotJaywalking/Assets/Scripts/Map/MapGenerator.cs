using System.Collections.Generic;
using UnityEngine;
using DoNotJaywalking.Core;

namespace DoNotJaywalking.Map
{
    /// <summary>
    /// 플레이어의 전진에 맞춰 앞쪽 지형 라인을 무한 생성하고,
    /// 지나간 뒤쪽 라인을 오브젝트 풀로 회수하는 절차적 맵 생성기입니다.
    /// 거리가 멀어질수록 안전지대 간격(위험 구간 길이)이 점진적으로 늘어납니다.
    /// </summary>
    public class MapGenerator : MonoBehaviour
    {
        public static MapGenerator Instance { get; private set; }

        [Header("References")]
        [SerializeField] private Transform player;

        [Header("Lane Prefabs")]
        [SerializeField] private SafeZoneLane safeZonePrefab;
        [SerializeField] private RoadLane roadPrefab;
        [SerializeField] private CrosswalkLane crosswalkPrefab;
        [SerializeField] private LaneBase railPrefab;
        [SerializeField] private LaneBase riverPrefab;

        [Header("Crosswalk Settings")]
        [SerializeField, Range(0f, 1f)] private float crosswalkChance = 0.30f;

        [Header("Generation Window")]
        [SerializeField] private int startBackRows = 5;
        [SerializeField] private int initialSafeRows = 2;
        [SerializeField] private int spawnAheadRows = 22;
        [SerializeField] private int despawnBehindRows = 8;

        [Header("Difficulty Progression")]
        [SerializeField] private int baseHazardLength = 4;      // 초반 위험 구간 길이 (4~5칸)
        [SerializeField] private int maxHazardLength = 10;      // 후반 최대 위험 구간 길이
        [SerializeField] private int rowsPerDifficultyStep = 25; // 25칸마다 난이도 단계 상승

        private readonly Queue<LaneBase> activeLanes = new();
        private readonly Dictionary<int, LaneBase> laneByRow = new();

        private int nextRowIndex;
        private int remainingHazardRows;
        private int remainingSafeRows;
        private int guaranteedPathX;
        private LaneType currentHazardType = LaneType.Road;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        public LaneBase GetLaneAt(int rowIndex)
        {
            return laneByRow.TryGetValue(rowIndex, out LaneBase lane) ? lane : null;
        }

        private void Start()
        {
            if (safeZonePrefab == null || roadPrefab == null)
            {
                Debug.LogError("[MapGenerator] safeZonePrefab과 roadPrefab을 인스펙터에 연결해 주세요!");
                return;
            }

            nextRowIndex = -startBackRows;

            // 시작 위치 뒤쪽과 출발 지점(0~1행)은 안전지대로 고정 생성
            int initialTotalSafe = startBackRows + initialSafeRows;
            for (int i = 0; i < initialTotalSafe; i++)
            {
                SpawnLane(safeZonePrefab, nextRowIndex++);
            }

            remainingSafeRows = 0;
            StartNextHazardSection();

            // 플레이어 앞쪽 초기 맵 채우기
            while (nextRowIndex <= spawnAheadRows)
            {
                SpawnNextProceduralRow();
            }
        }

        private void Update()
        {
            if (player == null) return;

            int playerRow = Mathf.RoundToInt(player.position.z);

            // 앞쪽 라인 보충 생성
            while (nextRowIndex <= playerRow + spawnAheadRows)
            {
                SpawnNextProceduralRow();
            }

            // 플레이어 뒤로 충분히 지나간 라인 회수
            while (activeLanes.Count > 0 && activeLanes.Peek().RowIndex < playerRow - despawnBehindRows)
            {
                LaneBase oldLane = activeLanes.Dequeue();
                laneByRow.Remove(oldLane.RowIndex);
                oldLane.CleanupLane();

                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(oldLane.gameObject);
                else
                    Destroy(oldLane.gameObject);
            }
        }

        private void SpawnNextProceduralRow()
        {
            if (remainingSafeRows > 0)
            {
                SpawnLane(safeZonePrefab, nextRowIndex++);
                remainingSafeRows--;

                if (remainingSafeRows <= 0)
                {
                    StartNextHazardSection();
                }
            }
            else if (remainingHazardRows > 0)
            {
                LaneBase prefab = GetHazardPrefab(currentHazardType);
                SpawnLane(prefab, nextRowIndex++);
                remainingHazardRows--;

                if (remainingHazardRows <= 0)
                {
                    // 위험 구간이 끝나면 1~2칸의 안전지대(인도) 배치
                    remainingSafeRows = Random.Range(1, 3);
                }
            }
        }

        private void StartNextHazardSection()
        {
            int difficultyStep = Mathf.Max(0, nextRowIndex / rowsPerDifficultyStep);
            int minLen = Mathf.Min(baseHazardLength + difficultyStep, maxHazardLength - 1);
            int maxLen = Mathf.Min(minLen + 2, maxHazardLength);

            remainingHazardRows = Random.Range(minLen, maxLen + 1);
            currentHazardType = PickHazardType();

            // 기찻길은 보통 1~2줄 연속으로 나오게 조절
            if (currentHazardType == LaneType.Rail)
            {
                remainingHazardRows = Random.Range(1, 3);
            }
        }

        private LaneType PickHazardType()
        {
            List<LaneType> candidates = new() { LaneType.Road, LaneType.Road, LaneType.Road };
            if (railPrefab != null) candidates.Add(LaneType.Rail);
            if (riverPrefab != null) candidates.Add(LaneType.River);

            return candidates[Random.Range(0, candidates.Count)];
        }

        private LaneBase GetHazardPrefab(LaneType type)
        {
            switch (type)
            {
                case LaneType.Rail:
                    return railPrefab != null ? railPrefab : roadPrefab;
                case LaneType.River:
                    return riverPrefab != null ? riverPrefab : roadPrefab;
                default:
                    // 차도 구간 중 일정 확률로 신호등 횡단보도 배치 (연속 횡단보도는 방지)
                    if (crosswalkPrefab != null &&
                        !(GetLaneAt(nextRowIndex - 1) is CrosswalkLane) &&
                        Random.value < crosswalkChance)
                    {
                        return crosswalkPrefab;
                    }
                    return roadPrefab;
            }
        }

        private void SpawnLane(LaneBase prefab, int rowIndex)
        {
            Vector3 spawnPos = new Vector3(0f, 0f, rowIndex);
            LaneBase lane = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefab, spawnPos, Quaternion.identity, transform)
                : Instantiate(prefab, spawnPos, Quaternion.identity, transform);

            float difficultyFactor = Mathf.Clamp01(Mathf.Max(0, rowIndex) / 120f);

            if (lane is SafeZoneLane safeLane)
            {
                int prevPathX = guaranteedPathX;
                int nextPathX = Mathf.Clamp(guaranteedPathX + Random.Range(-2, 3), -5, 5);
                SafeZoneLane prevSafeLane = GetLaneAt(rowIndex - 1) as SafeZoneLane;

                safeLane.InitSafeLane(rowIndex, difficultyFactor, prevPathX, nextPathX, prevSafeLane);
                guaranteedPathX = nextPathX;
            }
            else
            {
                lane.InitLane(rowIndex, difficultyFactor);
            }

            activeLanes.Enqueue(lane);
            laneByRow[rowIndex] = lane;
        }
    }
}
