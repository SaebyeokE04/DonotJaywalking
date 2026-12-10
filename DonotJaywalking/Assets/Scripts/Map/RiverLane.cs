using System.Collections.Generic;
using UnityEngine;
using DoNotJaywalking.Core;
using DoNotJaywalking.Obstacle;

namespace DoNotJaywalking.Map
{
    /// <summary>
    /// 강/하천 라인입니다.
    /// 통나무 발판을 오브젝트 풀로 흘려보내며, 플레이어가 착지했을 때 통나무 위인지 판정합니다.
    /// </summary>
    public class RiverLane : LaneBase
    {
        [Header("Log Settings")]
        [SerializeField] private LogMover[] logPrefabs;
        [SerializeField] private float minSpeed = 1.8f;
        [SerializeField] private float maxSpeed = 3.2f;
        [SerializeField] private float minSpawnInterval = 2.4f;
        [SerializeField] private float maxSpawnInterval = 3.8f;
        [SerializeField] private float spawnDistanceX = 14f;
        [SerializeField] private float despawnDistanceX = 16f;
        [SerializeField] private float logYOffset = -0.05f;
        [SerializeField] private int initialLogCount = 3;

        private readonly List<LogMover> activeLogs = new();

        private int laneDirection = 1;
        private float laneSpeed = 2.2f;
        private float spawnTimer;
        private bool isActive;

        public override void InitLane(int rowIndex, float difficultyFactor)
        {
            base.InitLane(rowIndex, difficultyFactor);
            CleanupLane();

            laneType = LaneType.River;
            // 연속된 강 줄은 번갈아 흐르도록 행 번호 짝/홀 기준으로 방향 결정
            laneDirection = (rowIndex % 2 == 0) ? 1 : -1;

            float speedMultiplier = 1f + difficultyFactor * 0.4f;
            laneSpeed = Random.Range(minSpeed, maxSpeed) * speedMultiplier;

            isActive = true;

            SpawnInitialLogs();
            ResetTimer();
        }

        private void Update()
        {
            if (!isActive || logPrefabs == null || logPrefabs.Length == 0)
                return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnLog(GetSpawnX());
                ResetTimer();
            }
        }

        private void SpawnInitialLogs()
        {
            if (logPrefabs == null || logPrefabs.Length == 0 || initialLogCount <= 0)
                return;

            float span = spawnDistanceX * 2f;
            float spacing = span / initialLogCount;

            for (int i = 0; i < initialLogCount; i++)
            {
                float xPos = -spawnDistanceX + spacing * (i + 0.5f) + Random.Range(-1.0f, 1.0f);
                SpawnLog(xPos);
            }
        }

        private void SpawnLog(float xPos)
        {
            LogMover prefab = logPrefabs[Random.Range(0, logPrefabs.Length)];
            if (prefab == null) return;

            Vector3 spawnPos = new Vector3(xPos, transform.position.y + logYOffset, transform.position.z);
            LogMover log = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(prefab, spawnPos, Quaternion.identity)
                : Instantiate(prefab, spawnPos, Quaternion.identity);

            log.Initialize(laneSpeed, laneDirection, despawnDistanceX, HandleLogDespawn);
            activeLogs.Add(log);
        }

        private void HandleLogDespawn(LogMover log)
        {
            activeLogs.Remove(log);

            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(log.gameObject);
            else if (log != null)
                Destroy(log.gameObject);
        }

        /// <summary>
        /// 플레이어 착지 시 해당 X 좌표에 밟을 수 있는 통나무가 있는지 반환합니다.
        /// </summary>
        public LogMover FindLogAt(float worldX, float forgivenessMargin = 0.25f)
        {
            for (int i = 0; i < activeLogs.Count; i++)
            {
                LogMover log = activeLogs[i];
                if (log != null && log.gameObject.activeSelf && log.ContainsX(worldX, forgivenessMargin))
                {
                    return log;
                }
            }

            return null;
        }

        public override void CleanupLane()
        {
            isActive = false;

            for (int i = activeLogs.Count - 1; i >= 0; i--)
            {
                LogMover log = activeLogs[i];
                if (log == null) continue;

                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(log.gameObject);
                else
                    Destroy(log.gameObject);
            }

            activeLogs.Clear();
        }

        private float GetSpawnX()
        {
            return laneDirection >= 0 ? -spawnDistanceX : spawnDistanceX;
        }

        private void ResetTimer()
        {
            spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
        }
    }
}
