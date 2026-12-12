using System.Collections;
using UnityEngine;
using DoNotJaywalking.Core;
using DoNotJaywalking.Map;
using DoNotJaywalking.Obstacle;

namespace DoNotJaywalking.Player
{
    /// <summary>
    /// 4방향 1칸 그리드 점프 이동, 정적 장애물 차단, 차량 충돌 판정을 담당합니다.
    /// 추후 3D 에셋 교체 시 visualModel 자식 오브젝트만 교체하면 됩니다.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [Header("Grid Movement")]
        [SerializeField] private float stepSize = 1f;
        [SerializeField] private float hopDuration = 0.12f;
        [SerializeField] private float hopHeight = 0.45f;
        [SerializeField] private int minGridX = -7;
        [SerializeField] private int maxGridX = 7;

        [Header("Collision & Obstacles")]
        [SerializeField] private LayerMask obstacleLayer;
        [SerializeField] private float obstacleCheckRadius = 0.35f;

        [Header("Visual (에셋 교체용 자식 모델)")]
        [SerializeField] private Transform visualModel;

        private Vector2Int currentGridPos;
        private bool isMoving;
        private Vector2Int? bufferedDir;
        private float baseY;
        private LogMover currentLog;
        private float currentLogLocalOffset;

        public Vector2Int CurrentGridPos => currentGridPos;

        private void Start()
        {
            baseY = transform.position.y;
            currentGridPos = new Vector2Int(
                Mathf.RoundToInt(transform.position.x / stepSize),
                Mathf.RoundToInt(transform.position.z / stepSize)
            );
            SnapToGrid();

            if (visualModel == null)
            {
                visualModel = transform;
            }
        }

        private void Update()
        {
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.State == GameState.GameOver) return;

            // 통나무 위에 서 있는 동안 통나무 속도에 맞춰 함께 이동
            if (!isMoving && currentLog != null)
            {
                if (!currentLog.gameObject.activeSelf)
                {
                    currentLog = null;
                    GameManager.Instance.TriggerGameOver("익사");
                    return;
                }

                // 통나무 슬롯 위치로 부드럽게 미끄러지며 함께 이동 (순간이동 느낌 제거)
                float desiredX = currentLog.transform.position.x + currentLogLocalOffset;
                Vector3 pos = transform.position;
                pos.x = Mathf.Lerp(pos.x, desiredX, Time.deltaTime * 18f);
                transform.position = pos;
                currentGridPos.x = Mathf.RoundToInt(pos.x / stepSize);

                // 통나무를 타고 화면 경계 바깥으로 밀려나면 게임오버
                if (transform.position.x < (minGridX - 0.8f) * stepSize ||
                    transform.position.x > (maxGridX + 0.8f) * stepSize)
                {
                    currentLog = null;
                    GameManager.Instance.TriggerGameOver("강 밖으로 떠내려감");
                    return;
                }
            }

            Vector2Int inputDir = ReadMoveInput();
            if (inputDir == Vector2Int.zero) return;

            // 대기 상태에서 첫 이동 키를 누르면 즉시 게임 시작
            if (GameManager.Instance.State == GameState.Ready)
            {
                GameManager.Instance.StartGame();
            }

            if (isMoving)
            {
                // 점프 도중 누른 입력 1개를 버퍼링하여 조작감 향상
                bufferedDir = inputDir;
            }
            else
            {
                TryMove(inputDir);
            }
        }

        private Vector2Int ReadMoveInput()
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                return Vector2Int.up;
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
                return Vector2Int.down;
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
                return Vector2Int.left;
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
                return Vector2Int.right;

            return Vector2Int.zero;
        }

        private void TryMove(Vector2Int dir)
        {
            FaceDirection(dir);

            // 통나무 위에서 움직일 때는 현재 실제 X 위치를 기준으로 가장 가까운 그리드에서 계산
            Vector2Int originGrid = currentGridPos;
            if (currentLog != null)
            {
                originGrid.x = Mathf.Clamp(Mathf.RoundToInt(transform.position.x / stepSize), minGridX, maxGridX);
            }

            Vector2Int targetGrid = originGrid + dir;

            // 좌우 도로 이탈 방지
            if (targetGrid.x < minGridX || targetGrid.x > maxGridX)
                return;

            // 통나무 위에서 같은 강 줄 좌우로 이동할 때는 통나무 기준 X를 유지하고,
            // 다른 줄(땅/차도/다른 강)로 이동할 때는 깔끔하게 그리드에 스냅
            Vector3 targetWorldPos;
            if (currentLog != null && dir.y == 0)
            {
                targetWorldPos = new Vector3(
                    Mathf.Clamp(transform.position.x + dir.x * stepSize, minGridX * stepSize, maxGridX * stepSize),
                    baseY,
                    targetGrid.y * stepSize
                );
            }
            else
            {
                targetWorldPos = GridToWorld(targetGrid);
            }

            // 정적 장애물(나무, 바리케이드 등) 체크
            if (IsBlockedByObstacle(targetWorldPos))
                return;

            currentLog = null;
            StartCoroutine(HopRoutine(targetGrid, targetWorldPos));
        }

        private IEnumerator HopRoutine(Vector2Int targetGrid, Vector3 targetWorldPos)
        {
            isMoving = true;

            Vector3 startPos = transform.position;
            float elapsed = 0f;

            while (elapsed < hopDuration)
            {
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.GameOver)
                {
                    isMoving = false;
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / hopDuration);

                Vector3 nextPos = Vector3.Lerp(startPos, targetWorldPos, t);
                nextPos.y = baseY + Mathf.Sin(t * Mathf.PI) * hopHeight;
                transform.position = nextPos;

                yield return null;
            }

            currentGridPos = targetGrid;
            transform.position = targetWorldPos;
            isMoving = false;

            // 착지한 지형이 강(RiverLane)인지 확인하여 통나무 탑승 또는 익사 판정
            if (CheckRiverLanding())
                yield break;

            // 착지한 지형이 신호등 횡단보도(CrosswalkLane)면 신호 위반/준수 판정
            if (MapGenerator.Instance != null &&
                MapGenerator.Instance.GetLaneAt(currentGridPos.y) is CrosswalkLane crosswalkLane)
            {
                crosswalkLane.OnPlayerEntered();
            }

            GameManager.Instance?.UpdateForwardProgress(currentGridPos.y);

            // 버퍼에 저장된 다음 입력이 있으면 즉시 연속 이동
            if (bufferedDir.HasValue)
            {
                Vector2Int nextDir = bufferedDir.Value;
                bufferedDir = null;
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                {
                    TryMove(nextDir);
                }
            }
        }

        private void FaceDirection(Vector2Int dir)
        {
            if (visualModel == null) return;
            Vector3 lookDir = new Vector3(dir.x, 0f, dir.y);
            if (lookDir != Vector3.zero)
            {
                visualModel.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            }
        }

        private bool IsBlockedByObstacle(Vector3 targetWorldPos)
        {
            if (obstacleLayer.value == 0) return false;
            Vector3 checkCenter = targetWorldPos + Vector3.up * 0.5f;
            return Physics.CheckSphere(checkCenter, obstacleCheckRadius, obstacleLayer, QueryTriggerInteraction.Ignore);
        }

        private Vector3 GridToWorld(Vector2Int gridPos)
        {
            return new Vector3(gridPos.x * stepSize, baseY, gridPos.y * stepSize);
        }

        private void SnapToGrid()
        {
            transform.position = GridToWorld(currentGridPos);
        }

        private void OnTriggerEnter(Collider other)
        {
            CheckVehicleHit(other.gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            CheckVehicleHit(collision.gameObject);
        }

        private bool CheckRiverLanding()
        {
            if (MapGenerator.Instance == null) return false;

            LaneBase lane = MapGenerator.Instance.GetLaneAt(currentGridPos.y);
            if (lane is RiverLane riverLane)
            {
                LogMover log = riverLane.FindLogAt(transform.position.x);
                if (log != null)
                {
                    currentLog = log;
                    // 즉시 텔레포트하지 않고 목표 슬롯 오프셋만 저장 -> Update에서 부드럽게 정렬
                    currentLogLocalOffset = log.GetSnappedWorldX(transform.position.x) - log.transform.position.x;
                    return false;
                }

                // 통나무 없이 물에 착지 -> 익사!
                bufferedDir = null;
                GameManager.Instance?.TriggerGameOver("익사");
                return true;
            }

            currentLog = null;
            return false;
        }

        private void CheckVehicleHit(GameObject hitObject)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            // VehicleMover 컴포넌트가 있는 차량/기차와 부딪히면 게임오버 처리
            VehicleMover vehicle = hitObject.GetComponentInParent<VehicleMover>();
            if (vehicle != null)
            {
                StopAllCoroutines();
                isMoving = false;
                currentLog = null;
                GameManager.Instance.TriggerGameOver(vehicle.DeathReason);
            }
        }
    }
}
