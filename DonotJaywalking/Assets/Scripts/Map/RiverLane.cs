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
        [SerializeField] private float minSpeed = 1.6f;
        [SerializeField] private float maxSpeed = 3.8f;
        [SerializeField, Range(0f, 0.5f)] private float perLogSpeedVariance = 0.25f; // 통나무 개별 속도 랜덤 편차 (±25%)
        [SerializeField] private float minSpawnInterval = 1.6f;
        [SerializeField] private float maxSpawnInterval = 4.2f;
        [SerializeField] private float minLogGap = 0.35f; // 뒤 통나무가 앞 통나무를 뚫고 겹치지 않게 최소 간격 유지
        [SerializeField] private float spawnDistanceX = 14f;
        [SerializeField] private float despawnDistanceX = 16f;
        [SerializeField] private float logYOffset = -0.05f;
        [SerializeField] private int initialLogCount = 3;

        [Header("Boundary Visual (강 이탈 위험 경계선)")]
        [SerializeField] private float dangerBoundaryX = 7.8f;
        [SerializeField] private Color boundaryColor = new Color(1f, 0.2f, 0.15f);

        private static Material sharedBoundaryMaterial;
        private bool markersCreated;

        private readonly List<LogMover> activeLogs = new();

        private int laneDirection = 1;
        private float laneSpeed = 2.2f;
        private float spawnTimer;
        private bool isActive;

        private void Awake()
        {
            EnsureBoundaryMarkers();
        }

        private void EnsureBoundaryMarkers()
        {
            if (markersCreated) return;
            markersCreated = true;

            if (sharedBoundaryMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                sharedBoundaryMaterial = new Material(shader);
                sharedBoundaryMaterial.color = boundaryColor;
            }

            CreateBoundaryMarker("LeftDangerLine", -dangerBoundaryX);
            CreateBoundaryMarker("RightDangerLine", dangerBoundaryX);
        }

        private void CreateBoundaryMarker(string markerName, float localX)
        {
            // 물 위에 떠 있는 빨간 위험 경계 라인
            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = markerName;
            line.transform.SetParent(transform, false);
            line.transform.localPosition = new Vector3(localX, 0.05f, 0f);
            line.transform.localScale = new Vector3(0.22f, 0.24f, 1.0f);

            Collider lineCol = line.GetComponent<Collider>();
            if (lineCol != null) Destroy(lineCol);

            Renderer lineRenderer = line.GetComponent<Renderer>();
            if (lineRenderer != null) lineRenderer.sharedMaterial = sharedBoundaryMaterial;

            // 멀리서도 잘 보이도록 경계 부표 기둥 추가
            GameObject buoy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            buoy.name = markerName + "_Buoy";
            buoy.transform.SetParent(transform, false);
            buoy.transform.localPosition = new Vector3(localX, 0.32f, 0f);
            buoy.transform.localScale = new Vector3(0.26f, 0.28f, 0.26f);

            Collider buoyCol = buoy.GetComponent<Collider>();
            if (buoyCol != null) Destroy(buoyCol);

            Renderer buoyRenderer = buoy.GetComponent<Renderer>();
            if (buoyRenderer != null) buoyRenderer.sharedMaterial = sharedBoundaryMaterial;
        }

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

            PreventLogOverlap();

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnLog(GetSpawnX());
                ResetTimer();
            }
        }

        /// <summary>
        /// 통나무마다 개별 랜덤 속도를 주더라도, 빠른 통나무가 앞의 느린 통나무를
        /// 뚫고 지나가지(겹치지) 않도록 가까이 붙으면 앞 통나무 속도에 맞춥니다.
        /// </summary>
        private void PreventLogOverlap()
        {
            for (int i = 0; i < activeLogs.Count; i++)
            {
                LogMover behind = activeLogs[i];
                if (behind == null || !behind.gameObject.activeSelf) continue;

                for (int j = 0; j < activeLogs.Count; j++)
                {
                    if (i == j) continue;
                    LogMover ahead = activeLogs[j];
                    if (ahead == null || !ahead.gameObject.activeSelf) continue;

                    float forwardDelta = (ahead.transform.position.x - behind.transform.position.x) * laneDirection;
                    if (forwardDelta <= 0f) continue;

                    float minCenterDist = behind.GetHalfWidth() + ahead.GetHalfWidth() + minLogGap;
                    if (forwardDelta <= minCenterDist && behind.Speed > ahead.Speed)
                    {
                        behind.SetSpeed(ahead.Speed);
                    }
                }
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

            float randomFactor = Random.Range(1f - perLogSpeedVariance, 1f + perLogSpeedVariance);
            float individualSpeed = Mathf.Max(1.0f, laneSpeed * randomFactor);
            log.Initialize(individualSpeed, laneDirection, despawnDistanceX, HandleLogDespawn);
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
