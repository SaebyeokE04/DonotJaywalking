using System.Collections;
using UnityEngine;
using DoNotJaywalking.Core;
using DoNotJaywalking.Obstacle;

namespace DoNotJaywalking.Map
{
    /// <summary>
    /// 기찻길 라인입니다.
    /// 평소에는 비어 있다가 경보등이 깜빡이는 전조 연출(warningDuration) 후 초고속 기차가 통과합니다.
    /// </summary>
    public class RailLane : LaneBase
    {
        [Header("Train Settings")]
        [SerializeField] private VehicleMover trainPrefab;
        [SerializeField] private float trainSpeed = 28f;
        [SerializeField] private float minCooldown = 4.0f;
        [SerializeField] private float maxCooldown = 7.5f;
        [SerializeField] private float warningDuration = 1.5f;
        [SerializeField] private float blinkInterval = 0.15f;
        [SerializeField] private float spawnDistanceX = 24f;
        [SerializeField] private float despawnDistanceX = 28f;
        [SerializeField] private float trainYOffset = 0.65f;

        [Header("Warning Visual (경보등 오브젝트)")]
        [SerializeField] private GameObject warningIndicator;

        [Header("Track Visual (철로 모델 자동 타일링)")]
        [SerializeField] private GameObject trackSegmentPrefab;
        [SerializeField] private float trackSpanX = 20f;
        [SerializeField] private float trackSpacing = 1f;
        [SerializeField] private float trackYOffset = 0.01f;
        [SerializeField] private float trackRotationY = 90f;
        [SerializeField] private Vector3 trackScale = Vector3.one;

        private bool tracksCreated;
        private int laneDirection = 1;
        private float currentMinCooldown;
        private float currentMaxCooldown;
        private VehicleMover activeTrain;
        private Coroutine cycleRoutine;

        private void Awake()
        {
            EnsureRailTracks();
        }

        private void EnsureRailTracks()
        {
            if (tracksCreated || trackSegmentPrefab == null) return;
            tracksCreated = true;

            Transform container = new GameObject("RailTracks").transform;
            container.SetParent(transform, false);

            Quaternion rot = Quaternion.Euler(0f, trackRotationY, 0f);
            float step = Mathf.Max(0.25f, trackSpacing);

            for (float x = -trackSpanX; x <= trackSpanX + 0.01f; x += step)
            {
                GameObject seg = Instantiate(trackSegmentPrefab, container);
                seg.transform.localPosition = new Vector3(x, trackYOffset, 0f);
                seg.transform.localRotation = rot;
                seg.transform.localScale = trackScale;
            }
        }

        public override void InitLane(int rowIndex, float difficultyFactor)
        {
            base.InitLane(rowIndex, difficultyFactor);
            CleanupLane();

            laneType = LaneType.Rail;
            laneDirection = Random.value < 0.5f ? 1 : -1;

            float cooldownScale = Mathf.Lerp(1f, 0.7f, Mathf.Clamp01(difficultyFactor));
            currentMinCooldown = Mathf.Max(2.2f, minCooldown * cooldownScale);
            currentMaxCooldown = Mathf.Max(currentMinCooldown + 1.0f, maxCooldown * cooldownScale);

            if (warningIndicator != null)
            {
                warningIndicator.SetActive(false);
            }

            if (trainPrefab != null)
            {
                cycleRoutine = StartCoroutine(TrainCycleRoutine());
            }
        }

        private IEnumerator TrainCycleRoutine()
        {
            // 첫 기차는 너무 갑자기 오지 않도록 약간의 초기 대기
            yield return new WaitForSeconds(Random.Range(1.5f, currentMaxCooldown));

            while (true)
            {
                // 1) 전조 연출: 경보등 깜빡임 + 기차 경보음
                SoundManager.Instance?.PlayTrainWarning();
                float elapsed = 0f;
                bool lightOn = false;

                while (elapsed < warningDuration)
                {
                    lightOn = !lightOn;
                    if (warningIndicator != null)
                        warningIndicator.SetActive(lightOn);

                    yield return new WaitForSeconds(blinkInterval);
                    elapsed += blinkInterval;
                }

                if (warningIndicator != null)
                    warningIndicator.SetActive(true);

                // 2) 초고속 기차 소환 및 통과
                SpawnTrain();

                // 기차가 화면을 빠져나갈 때까지 경보등 유지
                while (activeTrain != null && activeTrain.gameObject.activeSelf)
                {
                    yield return null;
                }

                if (warningIndicator != null)
                    warningIndicator.SetActive(false);

                // 3) 다음 기차까지 대기
                yield return new WaitForSeconds(Random.Range(currentMinCooldown, currentMaxCooldown));
            }
        }

        private void SpawnTrain()
        {
            float spawnX = laneDirection >= 0 ? -spawnDistanceX : spawnDistanceX;
            Vector3 spawnPos = new Vector3(spawnX, transform.position.y + trainYOffset, transform.position.z);

            activeTrain = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(trainPrefab, spawnPos, Quaternion.identity)
                : Instantiate(trainPrefab, spawnPos, Quaternion.identity);

            activeTrain.Initialize(trainSpeed, laneDirection, despawnDistanceX, HandleTrainDespawn);
        }

        private void HandleTrainDespawn(VehicleMover train)
        {
            if (activeTrain == train)
                activeTrain = null;

            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(train.gameObject);
            else if (train != null)
                Destroy(train.gameObject);
        }

        public override void CleanupLane()
        {
            if (cycleRoutine != null)
            {
                StopCoroutine(cycleRoutine);
                cycleRoutine = null;
            }

            if (warningIndicator != null)
            {
                warningIndicator.SetActive(false);
            }

            if (activeTrain != null)
            {
                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(activeTrain.gameObject);
                else
                    Destroy(activeTrain.gameObject);

                activeTrain = null;
            }
        }
    }
}
