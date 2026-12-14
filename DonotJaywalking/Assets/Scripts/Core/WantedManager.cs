using System;
using UnityEngine;

namespace DoNotJaywalking.Core
{
    /// <summary>
    /// 무단횡단 시 수배 단계(0~5)와 보너스 점수, 경찰차 출몰 확률을 관리합니다.
    /// </summary>
    public class WantedManager : MonoBehaviour
    {
        public static WantedManager Instance { get; private set; }

        [Header("Wanted Settings")]
        [SerializeField] private int maxWantedLevel = 5;
        [SerializeField] private int jaywalkBonusScore = 5;
        [SerializeField] private float policeSpeedMultiplier = 1.55f;
        [SerializeField] private float policeSpeedBonusPerLevel = 0.2f; // 수배 1단계 오를 때마다 경찰차 속도 배율 추가 상승

        // 수배 단계(0~5)별 일반 차도 경찰차 등장 확률
        private static readonly float[] PoliceChanceByLevel = { 0f, 0.15f, 0.30f, 0.45f, 0.65f, 0.85f };

        public int WantedLevel { get; private set; }
        public int MaxWantedLevel => maxWantedLevel;
        public float PoliceSpeedMultiplier => policeSpeedMultiplier + Mathf.Max(0, WantedLevel - 1) * policeSpeedBonusPerLevel;

        public float PoliceSpawnChance
        {
            get
            {
                if (WantedLevel <= 0) return 0f;
                int index = Mathf.Clamp(WantedLevel, 0, PoliceChanceByLevel.Length - 1);
                return PoliceChanceByLevel[index];
            }
        }

        public event Action<int, int> OnWantedChanged;
        public event Action<string, Color> OnAlertMessage;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            WantedLevel = 0;
            OnWantedChanged?.Invoke(WantedLevel, maxWantedLevel);
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            // 에디터 테스트 전용: F2 수배 +1 / F3 수배 -1 (최종 빌드에서는 자동 제외)
            if (Input.GetKeyDown(KeyCode.F2))
            {
                SetWantedLevelDebug(WantedLevel + 1);
            }
            else if (Input.GetKeyDown(KeyCode.F3))
            {
                SetWantedLevelDebug(WantedLevel - 1);
            }
        }

        private void SetWantedLevelDebug(int newLevel)
        {
            int clamped = Mathf.Clamp(newLevel, 0, maxWantedLevel);
            if (clamped == WantedLevel) return;

            WantedLevel = clamped;
            OnWantedChanged?.Invoke(WantedLevel, maxWantedLevel);
            Debug.Log($"[WantedManager][DEBUG] 수배 단계 변경: {WantedLevel}/{maxWantedLevel} (경찰차 확률: {PoliceSpawnChance * 100f:0}%)");
        }
#endif

        /// <summary>
        /// 빨간불(보행자 적신호)에 횡단보도를 건넜을 때 호출됩니다.
        /// 보너스 점수를 지급하고 수배 단계를 올립니다.
        /// </summary>
        public void ReportJaywalk()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            GameManager.Instance.AddBonusScore(jaywalkBonusScore);

            if (WantedLevel < maxWantedLevel)
            {
                WantedLevel++;
            }

            OnWantedChanged?.Invoke(WantedLevel, maxWantedLevel);

            string msg = WantedLevel >= maxWantedLevel
                ? $"무단횡단! +{jaywalkBonusScore}점 (최고 수배 {WantedLevel}단계!)"
                : $"무단횡단! +{jaywalkBonusScore}점 (수배 {WantedLevel}단계)";

            OnAlertMessage?.Invoke(msg, new Color(1f, 0.3f, 0.25f));
            SoundManager.Instance?.PlayJaywalk();
            Debug.Log($"[WantedManager] {msg} | 경찰차 확률: {PoliceSpawnChance * 100f:0}%");
        }

        /// <summary>
        /// 초록불(보행자 녹색 신호)에 횡단보도를 정상적으로 건넜을 때 호출됩니다.
        /// 수배 중이었다면 수배 단계를 1 낮춥니다.
        /// </summary>
        public void ReportCleanCrossing()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            if (WantedLevel > 0)
            {
                WantedLevel--;
                OnWantedChanged?.Invoke(WantedLevel, maxWantedLevel);
                OnAlertMessage?.Invoke($"신호 준수! 수배 감소 ({WantedLevel}단계)", new Color(0.3f, 0.95f, 0.45f));
                SoundManager.Instance?.PlayCleanCross();
            }
        }

        /// <summary>
        /// 수배 면제 아이템 획득 시 수배 단계를 amount만큼 낮춥니다.
        /// 이미 수배가 0이면 false를 반환해 대체 보너스 점수를 지급할 수 있게 합니다.
        /// </summary>
        public bool ReduceWanted(int amount)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return false;

            if (WantedLevel <= 0 || amount <= 0)
                return false;

            int before = WantedLevel;
            WantedLevel = Mathf.Max(0, WantedLevel - amount);
            int reduced = before - WantedLevel;

            OnWantedChanged?.Invoke(WantedLevel, maxWantedLevel);
            OnAlertMessage?.Invoke($"수배 면제! 수배 -{reduced} ({WantedLevel}단계)", new Color(0.35f, 0.85f, 1f));
            SoundManager.Instance?.PlayCleanCross();
            return true;
        }
    }
}
