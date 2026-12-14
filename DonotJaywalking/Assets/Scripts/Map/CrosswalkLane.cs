using UnityEngine;
using DoNotJaywalking.Core;

namespace DoNotJaywalking.Map
{
    public enum CrosswalkSignal
    {
        PedestrianGreen, // 보행자 초록불 (차량 정지, 안전)
        PedestrianRed    // 보행자 빨간불 (차량 주행, 건너면 무단횡단!)
    }

    /// <summary>
    /// 신호등이 있는 횡단보도 차선입니다.
    /// 보행자 초록불일 때는 차량이 정지하고, 빨간불일 때 건너면 무단횡단 보너스 점수와 함께 수배 단계가 상승합니다.
    /// </summary>
    public class CrosswalkLane : RoadLane
    {
        [Header("Traffic Light Settings")]
        [SerializeField] private float greenDuration = 2.0f; // 안전한 시간 (차량 빨간불 정지)
        [SerializeField] private float redDuration = 5.0f;   // 위험한 시간 (차량 초록불 주행 · 무단횡단)
        [SerializeField] private GameObject greenLightIndicator;
        [SerializeField] private GameObject redLightIndicator;

        [Header("Crosswalk Visual (흰색 횡단보도 줄무늬 자동 생성)")]
        [SerializeField] private bool createZebraStripes = true;
        [SerializeField] private float stripeRangeX = 20f;
        [SerializeField] private float stripeSpacing = 3.0f;

        private static Material sharedStripeMaterial;
        private bool stripesCreated;

        private CrosswalkSignal currentSignal;
        private float signalTimer;
        private bool evaluatedByPlayer;

        protected override bool CanSpawnNow => isActive && currentSignal == CrosswalkSignal.PedestrianRed;
        protected override bool AllowPoliceSpawn => false; // 횡단보도에는 경찰차 미생성 (일반 차도 단속 전용)

        private void Awake()
        {
            EnsureCrosswalkStripes();
        }

        private void EnsureCrosswalkStripes()
        {
            if (!createZebraStripes || stripesCreated) return;
            stripesCreated = true;

            if (sharedStripeMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                sharedStripeMaterial = new Material(shader);
                sharedStripeMaterial.color = new Color(0.96f, 0.96f, 0.96f);
            }

            Transform container = new GameObject("ZebraStripes").transform;
            container.SetParent(transform, false);

            for (float x = -stripeRangeX; x <= stripeRangeX + 0.01f; x += stripeSpacing)
            {
                CreateStripe(container, x, -0.34f);
                CreateStripe(container, x, -0.115f);
                CreateStripe(container, x, 0.115f);
                CreateStripe(container, x, 0.34f);
            }
        }

        private void CreateStripe(Transform parent, float localX, float localZ)
        {
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.name = "Stripe";
            stripe.transform.SetParent(parent, false);
            stripe.transform.localPosition = new Vector3(localX, 0.015f, localZ);
            stripe.transform.localScale = new Vector3(1.0f, 0.02f, 0.11f);

            Collider col = stripe.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = stripe.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = sharedStripeMaterial;
        }

        public override void InitLane(int rowIndex, float difficultyFactor)
        {
            base.InitLane(rowIndex, difficultyFactor);

            evaluatedByPlayer = false;

            // 횡단보도마다 신호 시작 시점을 약간씩 다르게 설정
            currentSignal = Random.value < 0.5f ? CrosswalkSignal.PedestrianGreen : CrosswalkSignal.PedestrianRed;
            signalTimer = Random.Range(1.2f, currentSignal == CrosswalkSignal.PedestrianGreen ? greenDuration : redDuration);

            ApplySignalState();
        }

        protected override void Update()
        {
            if (isActive)
            {
                signalTimer -= Time.deltaTime;
                if (signalTimer <= 0f)
                {
                    ToggleSignal();
                }
            }

            base.Update();
        }

        private void ToggleSignal()
        {
            if (currentSignal == CrosswalkSignal.PedestrianGreen)
            {
                currentSignal = CrosswalkSignal.PedestrianRed;
                signalTimer = redDuration;
            }
            else
            {
                currentSignal = CrosswalkSignal.PedestrianGreen;
                signalTimer = greenDuration;
            }

            ApplySignalState();
        }

        private void ApplySignalState()
        {
            bool isVehicleStop = currentSignal == CrosswalkSignal.PedestrianGreen;

            // 차량 신호등 기준: 차가 멈출 때(보행자 안전) 빨간불, 차가 달릴 때(건너면 무단횡단) 초록불
            if (redLightIndicator != null) redLightIndicator.SetActive(isVehicleStop);
            if (greenLightIndicator != null) greenLightIndicator.SetActive(!isVehicleStop);

            // 차량 정지 신호(빨간불)면 일반 차량 일시 정지 (경찰차는 ignoreTrafficLight로 무시!)
            for (int i = 0; i < activeVehicles.Count; i++)
            {
                if (activeVehicles[i] != null)
                {
                    activeVehicles[i].SetStopped(isVehicleStop);
                }
            }
        }

        /// <summary>
        /// 플레이어가 이 횡단보도 행에 착지했을 때 신호 준수/무단횡단을 1회 판정합니다.
        /// </summary>
        public void OnPlayerEntered()
        {
            if (evaluatedByPlayer) return;
            evaluatedByPlayer = true;

            if (currentSignal == CrosswalkSignal.PedestrianRed)
            {
                WantedManager.Instance?.ReportJaywalk();
            }
            else
            {
                WantedManager.Instance?.ReportCleanCrossing();
            }
        }

        public override void CleanupLane()
        {
            evaluatedByPlayer = false;
            base.CleanupLane();
        }
    }
}
