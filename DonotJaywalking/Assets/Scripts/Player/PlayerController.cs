using System;
using System.Collections;
using System.Collections.Generic;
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
        [SerializeField] private float normalLogLandingMargin = 0.3f; // 일반 점프 통나무 착지 여유 마진
        [SerializeField] private float dashLogLandingMargin = 0.55f;  // 대시 착지 통나무 여유 마진

        [Header("Dash Skill (옵션 B: 2칸 순간 대시)")]
        [SerializeField] private int dashDistance = 2;
        [SerializeField] private float dashDuration = 0.16f;
        [SerializeField] private float dashHeight = 0.85f;
        [SerializeField] private float dashCooldown = 3.0f;
        [SerializeField] private float dashChordWindow = 0.055f; // 동시 입력(Space+방향키) 타이밍 오차 보정 유예 시간

        [Header("Near Miss Combo (옵션 B: 아슬아슬 회피)")]
        [SerializeField] private float nearMissEdgeDistance = 0.85f;
        [SerializeField] private int nearMissBaseBonus = 2;
        [SerializeField] private float nearMissComboWindow = 5.0f;

        [Header("Fever Mode (옵션 C: 무적 피버타임)")]
        [SerializeField] private int feverSmashBonus = 5;
        [SerializeField] private float feverEndGraceDuration = 0.5f; // 피버 종료 직후 안전 착지용 무적 유예 시간
        [SerializeField] private Color feverGlowColor = new Color(1f, 0.85f, 0.1f);

        [Header("Visual (에셋 교체용 자식 모델)")]
        [SerializeField] private Transform visualModel;

        public event Action<float, float> OnDashCooldownChanged;
        public event Action<float> OnFeverTimeChanged;
        public event Action<int, int, float> OnNearMissCombo;

        private Vector2Int currentGridPos;
        private Vector2Int facingDir = Vector2Int.up;
        private bool isMoving;
        private bool isDashing;
        private bool isWaitingDashChord;
        private Vector2Int? bufferedDir;
        private float baseY;
        private LogMover currentLog;
        private float currentLogLocalOffset;
        private float lastHopStartTime = -10f;
        private Vector2Int lastHopOriginGrid;
        private Coroutine activeMoveCoroutine;

        private float dashCooldownRemaining;
        private float feverTimeRemaining;
        private float feverGraceRemaining;
        private int nearMissCombo;
        private float lastNearMissTime = -10f;
        private readonly HashSet<int> nearMissedVehicleIds = new();

        private Renderer[] visualRenderers;
        private Color[] originalVisualColors;
        private Vector3 originalVisualScale = Vector3.one;
        private GameObject feverAuraRoot;
        private Renderer[] feverAuraRenderers;
        private Material feverAuraMaterial;
        private CharacterProceduralAnimator proceduralAnimator;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public Vector2Int CurrentGridPos => currentGridPos;
        public bool IsFeverActive => feverTimeRemaining > 0f;
        public bool IsInvincible => feverTimeRemaining > 0f || feverGraceRemaining > 0f;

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

            originalVisualScale = visualModel.localScale;
            visualRenderers = visualModel.GetComponentsInChildren<Renderer>();
            originalVisualColors = new Color[visualRenderers.Length];
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null && visualRenderers[i].material != null)
                {
                    originalVisualColors[i] = visualRenderers[i].material.color;
                }
                else
                {
                    originalVisualColors[i] = Color.white;
                }
            }

            CreateFeverAura();

            // Kenney 캐릭터 본(팔·다리·몸통)을 자동 탐색해 T-포즈 해제 및 점프 애니메이션 적용
            proceduralAnimator = GetComponent<CharacterProceduralAnimator>();
            if (proceduralAnimator == null)
            {
                proceduralAnimator = gameObject.AddComponent<CharacterProceduralAnimator>();
            }
            proceduralAnimator.Initialize(visualModel);

            OnDashCooldownChanged?.Invoke(0f, dashCooldown);
            OnFeverTimeChanged?.Invoke(0f);
        }

        /// <summary>
        /// 피버 무적 상태를 캐릭터만 보고도 한눈에 알 수 있도록 발밑 황금 회전 오라 링을 생성합니다.
        /// </summary>
        private void CreateFeverAura()
        {
            feverAuraRoot = new GameObject("FeverAura");
            feverAuraRoot.transform.SetParent(transform, false);
            feverAuraRoot.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            feverAuraMaterial = new Material(shader);
            feverAuraMaterial.color = feverGlowColor;

            // 바닥에 납작하게 퍼지는 황금 원판 + 회전하는 4개의 빛 조각으로 확실한 무적 오라 연출
            List<Renderer> auraList = new();

            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "AuraDisc";
            disc.transform.SetParent(feverAuraRoot.transform, false);
            disc.transform.localScale = new Vector3(1.45f, 0.03f, 1.45f);
            Destroy(disc.GetComponent<Collider>());
            Renderer discRenderer = disc.GetComponent<Renderer>();
            discRenderer.sharedMaterial = feverAuraMaterial;
            auraList.Add(discRenderer);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                orb.name = $"AuraSpark_{i}";
                orb.transform.SetParent(feverAuraRoot.transform, false);
                orb.transform.localPosition = new Vector3(Mathf.Cos(angle) * 0.72f, 0.35f, Mathf.Sin(angle) * 0.72f);
                orb.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
                orb.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                Destroy(orb.GetComponent<Collider>());
                Renderer orbRenderer = orb.GetComponent<Renderer>();
                orbRenderer.sharedMaterial = feverAuraMaterial;
                auraList.Add(orbRenderer);
            }

            feverAuraRenderers = auraList.ToArray();
            feverAuraRoot.SetActive(false);
        }

        private void Update()
        {
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.State == GameState.GameOver ||
                GameManager.Instance.State == GameState.Paused)
                return;

            UpdateTimers();

            // 통나무 위에 서 있는 동안 통나무 슬롯 위치로 부드럽게 이동
            if (!isMoving && currentLog != null)
            {
                if (!currentLog.gameObject.activeSelf)
                {
                    currentLog = null;
                    if (!IsInvincible)
                    {
                        GameManager.Instance.TriggerGameOver("익사");
                        return;
                    }
                }
                else
                {
                    // 통나무 슬롯 위치로 부드럽게 미끄러지며 함께 이동 (순간이동 느낌 제거)
                    float desiredX = currentLog.transform.position.x + currentLogLocalOffset;
                    Vector3 pos = transform.position;
                    pos.x = Mathf.Lerp(pos.x, desiredX, Time.deltaTime * 18f);
                    transform.position = pos;
                    currentGridPos.x = Mathf.RoundToInt(pos.x / stepSize);

                    // 통나무를 타고 화면 경계 바깥으로 밀려나면 게임오버 (피버/유예 무적 중엔 경계에서 자동 하차)
                    if (transform.position.x < (minGridX - 0.8f) * stepSize ||
                        transform.position.x > (maxGridX + 0.8f) * stepSize)
                    {
                        currentLog = null;
                        if (IsInvincible)
                        {
                            Vector3 clamped = transform.position;
                            clamped.x = Mathf.Clamp(clamped.x, minGridX * stepSize, maxGridX * stepSize);
                            transform.position = clamped;
                            currentGridPos.x = Mathf.RoundToInt(clamped.x / stepSize);
                        }
                        else
                        {
                            GameManager.Instance.TriggerGameOver("강 밖으로 떠내려감");
                            return;
                        }
                    }
                }
            }

#if UNITY_EDITOR
            // 에디터 테스트 전용: F4 키로 피버 무적(3초) 즉시 발동 (최종 빌드에서는 자동 제외)
            if (GameManager.Instance.State == GameState.Playing && Input.GetKeyDown(KeyCode.F4))
            {
                ActivateFever(3f);
            }
#endif

            // 동시 입력 유예 대기 중에는 일반 이동 입력을 대시 방향으로 흡수
            if (isWaitingDashChord) return;

            // 대시 입력 체크 (Space 또는 LeftShift)
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift))
            {
                TryDash();
                return;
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

        private void UpdateTimers()
        {
            if (dashCooldownRemaining > 0f)
            {
                dashCooldownRemaining = Mathf.Max(0f, dashCooldownRemaining - Time.deltaTime);
                OnDashCooldownChanged?.Invoke(dashCooldownRemaining, dashCooldown);
            }

            if (feverTimeRemaining > 0f)
            {
                feverTimeRemaining = Mathf.Max(0f, feverTimeRemaining - Time.deltaTime);
                OnFeverTimeChanged?.Invoke(feverTimeRemaining);

                // 피버타임 중: 황금 발광(Emission) + 회전 오라 링 + 에너지 맥동 스케일
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                ApplyVisualTint(feverGlowColor, 0.45f + pulse * 0.45f, emissionIntensity: 0.6f + pulse * 0.8f);

                if (visualModel != null)
                {
                    visualModel.localScale = originalVisualScale * (1.04f + pulse * 0.08f);
                }

                if (feverAuraRoot != null)
                {
                    feverAuraRoot.SetActive(true);
                    feverAuraRoot.transform.Rotate(Vector3.up, 260f * Time.deltaTime, Space.Self);
                    if (feverAuraMaterial != null)
                    {
                        feverAuraMaterial.color = Color.Lerp(feverGlowColor, Color.white, pulse * 0.5f);
                    }
                }

                if (feverTimeRemaining <= 0f)
                {
                    // 피버 종료 직후 강/차선 위에서 억울하게 즉사하지 않도록 0.5초 안전 착지 유예 부여
                    feverGraceRemaining = feverEndGraceDuration;
                    GameManager.Instance?.ShowAlert("피버 종료!", Color.white);
                }
            }
            else if (feverGraceRemaining > 0f)
            {
                feverGraceRemaining = Mathf.Max(0f, feverGraceRemaining - Time.deltaTime);

                // 유예 시간 동안 오라와 캐릭터가 빠르게 하얗게 점멸하며 곧 무적이 끝남을 확실히 예고
                bool blinkOn = Mathf.FloorToInt(Time.time * 16f) % 2 == 0;
                ApplyVisualTint(Color.white, blinkOn ? 0.7f : 0.1f, emissionIntensity: blinkOn ? 0.8f : 0f);

                if (visualModel != null)
                    visualModel.localScale = originalVisualScale;

                if (feverAuraRoot != null)
                {
                    feverAuraRoot.SetActive(blinkOn);
                    feverAuraRoot.transform.Rotate(Vector3.up, 400f * Time.deltaTime, Space.Self);
                    if (feverAuraMaterial != null)
                        feverAuraMaterial.color = Color.white;
                }

                if (feverGraceRemaining <= 0f)
                {
                    RestoreVisualColors();

                    // 유예까지 끝났을 때 통나무 없는 물 위에 남아 있다면 익사 판정
                    if (!isMoving)
                    {
                        CheckRiverLanding();
                    }
                }
            }
        }

        private void ApplyVisualTint(Color targetColor, float blend, float emissionIntensity = 0f)
        {
            if (visualRenderers == null) return;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null && visualRenderers[i].material != null)
                {
                    Material mat = visualRenderers[i].material;
                    mat.color = Color.Lerp(originalVisualColors[i], targetColor, blend);

                    if (mat.HasProperty(EmissionColorId))
                    {
                        if (emissionIntensity > 0f)
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor(EmissionColorId, targetColor * emissionIntensity);
                        }
                        else
                        {
                            mat.SetColor(EmissionColorId, Color.black);
                        }
                    }
                }
            }
        }

        private void RestoreVisualColors()
        {
            if (visualModel != null)
                visualModel.localScale = originalVisualScale;

            if (feverAuraRoot != null)
                feverAuraRoot.SetActive(false);

            if (visualRenderers == null) return;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null && visualRenderers[i].material != null)
                {
                    Material mat = visualRenderers[i].material;
                    mat.color = originalVisualColors[i];
                    if (mat.HasProperty(EmissionColorId))
                    {
                        mat.SetColor(EmissionColorId, Color.black);
                    }
                }
            }
        }

        private Vector2Int ReadHeldDashDirection()
        {
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                return Vector2Int.left;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                return Vector2Int.right;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                return Vector2Int.down;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                return Vector2Int.up;

            return Vector2Int.zero;
        }

        private void TryDash()
        {
            // 타이틀(Ready) 화면에서는 Space/Shift로 대시 시작 금지 (갑작스러운 2칸 돌진 사고 방지)
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            if (dashCooldownRemaining > 0f || isWaitingDashChord) return;

            // 방향키를 Space보다 1~3프레임 먼저 눌러 일반 점프가 방금 시작된 경우 -> 그 방향 대시로 즉시 업그레이드!
            if (isMoving)
            {
                if (!isDashing && Time.time - lastHopStartTime <= dashChordWindow)
                {
                    if (activeMoveCoroutine != null) StopCoroutine(activeMoveCoroutine);
                    isMoving = false;
                    ExecuteDash(facingDir, lastHopOriginGrid);
                }
                return;
            }

            Vector2Int heldDir = ReadHeldDashDirection();
            if (heldDir != Vector2Int.zero)
            {
                ExecuteDash(heldDir, GetCurrentOriginGrid());
            }
            else
            {
                // Space를 방향키보다 1~3프레임 먼저 눌렀을 때를 대비해 0.055초간 방향키 입력을 기다림
                StartCoroutine(DashChordRoutine());
            }
        }

        private IEnumerator DashChordRoutine()
        {
            isWaitingDashChord = true;
            float elapsed = 0f;
            Vector2Int chosenDir = Vector2Int.up;

            while (elapsed < dashChordWindow)
            {
                if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                {
                    isWaitingDashChord = false;
                    yield break;
                }

                Vector2Int heldDir = ReadHeldDashDirection();
                if (heldDir != Vector2Int.zero)
                {
                    chosenDir = heldDir;
                    break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            isWaitingDashChord = false;
            ExecuteDash(chosenDir, GetCurrentOriginGrid());
        }

        private Vector2Int GetCurrentOriginGrid()
        {
            Vector2Int originGrid = currentGridPos;
            if (currentLog != null)
            {
                originGrid.x = Mathf.Clamp(Mathf.RoundToInt(transform.position.x / stepSize), minGridX, maxGridX);
            }
            return originGrid;
        }

        private void ExecuteDash(Vector2Int dashDir, Vector2Int originGrid)
        {
            facingDir = dashDir;
            FaceDirection(dashDir);

            // 선택한 대시 방향으로 최대 2칸(막히면 1칸) 착지 지점 탐색
            Vector2Int bestTargetGrid = originGrid;
            for (int step = dashDistance; step >= 1; step--)
            {
                Vector2Int candidate = originGrid + dashDir * step;
                if (candidate.x < minGridX || candidate.x > maxGridX) continue;

                Vector3 candidateWorld = GridToWorld(candidate);
                if (!IsBlockedByObstacle(candidateWorld) && !IsBlockedByStoppedVehicle(candidateWorld))
                {
                    bestTargetGrid = candidate;
                    break;
                }
            }

            if (bestTargetGrid == originGrid) return;

            dashCooldownRemaining = dashCooldown;
            OnDashCooldownChanged?.Invoke(dashCooldownRemaining, dashCooldown);

            currentLog = null;
            bufferedDir = null;
            SoundManager.Instance?.PlayDash();
            activeMoveCoroutine = StartCoroutine(HopRoutine(bestTargetGrid, GridToWorld(bestTargetGrid), dashDuration, dashHeight, isDashMove: true));
        }

        private void TryMove(Vector2Int dir)
        {
            facingDir = dir;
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

            // 정적 장애물(나무, 바리케이드 등) 또는 신호등에 정차 중인 차량 체크
            if (IsBlockedByObstacle(targetWorldPos) || IsBlockedByStoppedVehicle(targetWorldPos))
                return;

            currentLog = null;
            lastHopStartTime = Time.time;
            lastHopOriginGrid = originGrid;
            SoundManager.Instance?.PlayHop();
            activeMoveCoroutine = StartCoroutine(HopRoutine(targetGrid, targetWorldPos, hopDuration, hopHeight, isDashMove: false));
        }

        private IEnumerator HopRoutine(Vector2Int targetGrid, Vector3 targetWorldPos, float duration, float height, bool isDashMove)
        {
            isMoving = true;
            isDashing = isDashMove;
            proceduralAnimator?.OnJumpStart();

            Vector3 startPos = transform.position;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.GameOver)
                {
                    isMoving = false;
                    isDashing = false;
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                Vector3 nextPos = Vector3.Lerp(startPos, targetWorldPos, t);
                nextPos.y = baseY + Mathf.Sin(t * Mathf.PI) * height;
                transform.position = nextPos;

                yield return null;
            }

            currentGridPos = targetGrid;
            transform.position = targetWorldPos;
            isMoving = false;
            isDashing = false;
            proceduralAnimator?.OnJumpLand();

            // 착지한 지형이 강(RiverLane)인지 확인하여 통나무 탑승 또는 익사 판정
            if (CheckRiverLanding(isDashMove))
                yield break;

            // 착지한 지형이 신호등 횡단보도(CrosswalkLane)면 신호 위반/준수 판정
            if (MapGenerator.Instance != null &&
                MapGenerator.Instance.GetLaneAt(currentGridPos.y) is CrosswalkLane crosswalkLane)
            {
                crosswalkLane.OnPlayerEntered();
            }

            GameManager.Instance?.UpdateForwardProgress(currentGridPos.y);

            // 착지 직후 같은 차선(또는 방금 빠져나온 직전 칸)에서 달리는 차를 아슬아슬하게 피했는지 판정
            CheckNearMiss(startPos, targetWorldPos);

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

        private void CheckNearMiss(Vector3 previousPos, Vector3 currentPos)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            // 1) 현재 착지한 칸과 같은 차선(Z)에서 아슬아슬하게 빗겨간 차량 체크
            // 2) 방금 빠져나온 직전 칸과 같은 차선(Z)을 스쳐 지나간 차량 체크 (위기 탈출!)
            if (TryTriggerNearMissAt(currentPos)) return;
            TryTriggerNearMissAt(previousPos);
        }

        private bool TryTriggerNearMissAt(Vector3 checkPos)
        {
            Vector3 probeCenter = checkPos + Vector3.up * 0.5f;
            float searchRadius = nearMissEdgeDistance + 1.5f;

            Collider[] hits = Physics.OverlapSphere(
                probeCenter,
                searchRadius,
                ~0,
                QueryTriggerInteraction.Collide
            );

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                VehicleMover vehicle = col.GetComponentInParent<VehicleMover>();
                if (vehicle == null || vehicle.IsStopped) continue;

                // 반드시 같은 차선(Z 차이 0.45 미만)에 있는 차량만 인정 -> 옆 줄/인도 대기 중 오발동 차단!
                if (Mathf.Abs(vehicle.transform.position.z - checkPos.z) >= 0.45f)
                    continue;

                // 차량 콜라이더 표면(범퍼 끝) 기준 실제 거리가 nearMissEdgeDistance 이내일 때만 인정
                Vector3 closest = col.ClosestPoint(probeCenter);
                float edgeDist = Vector2.Distance(
                    new Vector2(closest.x, closest.z),
                    new Vector2(checkPos.x, checkPos.z)
                );

                if (edgeDist > nearMissEdgeDistance)
                    continue;

                if (RegisterNearMiss(vehicle))
                    return true;
            }

            return false;
        }

        private bool RegisterNearMiss(VehicleMover vehicle)
        {
            if (vehicle == null || vehicle.IsStopped) return false;

            int id = vehicle.GetInstanceID();
            if (nearMissedVehicleIds.Contains(id)) return false;

            nearMissedVehicleIds.Add(id);
            if (nearMissedVehicleIds.Count > 32) nearMissedVehicleIds.Clear();

            if (Time.time - lastNearMissTime <= nearMissComboWindow)
                nearMissCombo++;
            else
                nearMissCombo = 1;

            lastNearMissTime = Time.time;

            int bonus = nearMissBaseBonus * nearMissCombo;
            GameManager.Instance.AddBonusScore(bonus);
            SoundManager.Instance?.PlayNearMiss();

            if (OnNearMissCombo != null)
                OnNearMissCombo.Invoke(nearMissCombo, bonus, nearMissComboWindow);
            else
                GameManager.Instance.ShowAlert($"아슬아슬 회피! x{nearMissCombo} (+{bonus}점)", new Color(0.3f, 0.9f, 1f));

            return true;
        }

        public void ActivateFever(float duration)
        {
            feverTimeRemaining = Mathf.Max(feverTimeRemaining, duration);
            OnFeverTimeChanged?.Invoke(feverTimeRemaining);
            SoundManager.Instance?.PlayFeverStart();
            GameManager.Instance?.ShowAlert($"피버타임! {duration:0}초 무적!", feverGlowColor);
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

        /// <summary>
        /// 신호등에 멈춰 서 있는 차량은 즉사(교통사고) 대신 정적 장애물처럼 진입을 막아
        /// 플레이어가 자연스럽게 옆으로 피해 지나갈 수 있게 합니다.
        /// </summary>
        private bool IsBlockedByStoppedVehicle(Vector3 targetWorldPos)
        {
            // 피버 무적 중에는 정차 중인 차량도 막히지 않고 그대로 돌파!
            if (IsFeverActive) return false;

            Vector3 checkCenter = targetWorldPos + Vector3.up * 0.5f;
            Collider[] hits = Physics.OverlapSphere(checkCenter, obstacleCheckRadius, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < hits.Length; i++)
            {
                VehicleMover vehicle = hits[i].GetComponentInParent<VehicleMover>();
                if (vehicle != null && vehicle.IsStopped)
                {
                    return true;
                }
            }

            return false;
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
            if (TryHandleCollectible(other.gameObject)) return;
            CheckVehicleHit(other.gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (TryHandleCollectible(collision.gameObject)) return;
            CheckVehicleHit(collision.gameObject);
        }

        private bool TryHandleCollectible(GameObject hitObject)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return false;

            CollectibleItem item = hitObject.GetComponentInParent<CollectibleItem>();
            if (item == null || !item.TryCollect())
                return false;

            if (item.ItemType == CollectibleType.Coin)
            {
                GameManager.Instance.AddCoin(1, item.BonusScore);
                SoundManager.Instance?.PlayCoin();
                GameManager.Instance.ShowAlert($"코인 획득! +{item.BonusScore}점", new Color(1f, 0.9f, 0.25f));
            }
            else if (item.ItemType == CollectibleType.Fever)
            {
                ActivateFever(item.FeverDuration);
            }
            else if (item.ItemType == CollectibleType.ClearWanted)
            {
                bool reduced = WantedManager.Instance != null &&
                               WantedManager.Instance.ReduceWanted(item.WantedReduceAmount);
                if (!reduced)
                {
                    int fallbackBonus = Mathf.Max(10, item.BonusScore);
                    GameManager.Instance.AddBonusScore(fallbackBonus);
                    SoundManager.Instance?.PlayCoin();
                    GameManager.Instance.ShowAlert($"수배 면제 보너스! +{fallbackBonus}점", new Color(0.35f, 0.85f, 1f));
                }
            }

            return true;
        }

        private bool CheckRiverLanding(bool isDashLanding = false)
        {
            if (MapGenerator.Instance == null) return false;

            LaneBase lane = MapGenerator.Instance.GetLaneAt(currentGridPos.y);
            if (lane is RiverLane riverLane)
            {
                // 대시 착지 시 공중 체공 시간 동안 통나무가 이동하는 오차를 보정해 판정
                float margin = isDashLanding ? dashLogLandingMargin : normalLogLandingMargin;
                LogMover log = riverLane.FindLogAt(transform.position.x, margin);
                if (log != null)
                {
                    currentLog = log;
                    // 즉시 텔레포트하지 않고 목표 슬롯 오프셋만 저장 -> Update에서 부드럽게 정렬
                    currentLogLocalOffset = log.GetSnappedWorldX(transform.position.x) - log.transform.position.x;
                    return false;
                }

                // 피버 또는 종료 직후 유예 무적 중에는 물 위를 그냥 걸어 다닐 수 있음!
                if (IsInvincible)
                {
                    currentLog = null;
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

            // VehicleMover 컴포넌트가 있는 차량/기차와 부딪히면 처리
            VehicleMover vehicle = hitObject.GetComponentInParent<VehicleMover>();
            if (vehicle == null) return;

            // 대시 점프 중 달리는 기차/차량 위를 아슬아슬하게 뛰어넘으면 즉시 콤보 인정!
            if (isDashing)
            {
                if (vehicle.IsLethal) RegisterNearMiss(vehicle);
                return;
            }

            // 무적 피버타임 중이면 정차 차량이든 주행 차량이든 모두 날려버리며 보너스 점수 획득!
            if (IsFeverActive)
            {
                vehicle.ForceDespawn();
                SoundManager.Instance?.PlayFeverSmash();
                GameManager.Instance.AddBonusScore(feverSmashBonus);
                GameManager.Instance.ShowAlert($"피버 돌파! +{feverSmashBonus}점", feverGlowColor);
                return;
            }

            // 신호등 정차 중이거나 출발 직후 0.3초 유예 시간 동안은 교통사고로 즉사하지 않음
            if (!vehicle.IsLethal) return;

            // 피버 종료 직후 0.5초 안전 유예 중에는 충돌 즉사 방지 (차량 돌파 보너스는 없음)
            if (IsInvincible) return;

            StopAllCoroutines();
            isMoving = false;
            isDashing = false;
            isWaitingDashChord = false;
            currentLog = null;
            GameManager.Instance.TriggerGameOver(vehicle.DeathReason);
        }
    }
}
