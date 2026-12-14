using UnityEngine;
using DoNotJaywalking.Core;
using DoNotJaywalking.Player;

namespace DoNotJaywalking.CameraSystem
{
    /// <summary>
    /// 플레이어를 부드럽게 추종하면서 서서히 전진(자동 스크롤)합니다.
    /// 플레이어가 일정 거리 이상 뒤처지면 시간 초과(게임오버)를 발생시킵니다.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;

        [Header("Follow Settings")]
        [SerializeField] private Vector3 offset = new Vector3(1.5f, 10f, -6.5f);
        [SerializeField] private float smoothSpeed = 6f;
        [SerializeField] private float xFollowRatio = 0.55f;
        [SerializeField] private float maxCameraX = 4.5f;

        [Header("Auto Scroll Pressure")]
        [SerializeField] private float autoScrollSpeed = 0.8f;
        [SerializeField] private float maxAutoScrollSpeed = 2.6f;
        [SerializeField] private float scoreForMaxScrollSpeed = 250f;
        [SerializeField] private float maxBehindDistance = 4.5f;

        private float currentFocusZ;
        private PlayerController playerController;

        private void Start()
        {
            if (target != null)
            {
                playerController = target.GetComponent<PlayerController>();
                currentFocusZ = target.position.z;
                transform.position = CalculateDesiredPosition(target.position.x, currentFocusZ);
            }
        }

        private void LateUpdate()
        {
            if (target == null || GameManager.Instance == null) return;

            if (GameManager.Instance.State == GameState.Playing)
            {
                // 점수가 높아질수록 카메라 자동 스크롤 속도가 점진적으로 빨라짐
                float speedProgress = Mathf.Clamp01(GameManager.Instance.Score / Mathf.Max(1f, scoreForMaxScrollSpeed));
                float currentScrollSpeed = Mathf.Lerp(autoScrollSpeed, maxAutoScrollSpeed, speedProgress);
                currentFocusZ += currentScrollSpeed * Time.deltaTime;

                // 플레이어가 더 앞서가면 카메라 기준선도 즉시 따라감
                if (target.position.z > currentFocusZ)
                {
                    currentFocusZ = target.position.z;
                }

                // 플레이어가 카메라 뒤로 너무 밀려나면 게임오버 (피버/종료 유예 무적 중에는 버팀!)
                if (target.position.z < currentFocusZ - maxBehindDistance)
                {
                    if (playerController != null && playerController.IsInvincible)
                    {
                        currentFocusZ = target.position.z + maxBehindDistance;
                    }
                    else
                    {
                        GameManager.Instance.TriggerGameOver("시간 초과 (뒤처짐)");
                    }
                }
            }

            Vector3 desiredPos = CalculateDesiredPosition(target.position.x, currentFocusZ);
            transform.position = Vector3.Lerp(transform.position, desiredPos, smoothSpeed * Time.deltaTime);
        }

        private Vector3 CalculateDesiredPosition(float targetX, float focusZ)
        {
            float clampedX = Mathf.Clamp(targetX * xFollowRatio, -maxCameraX, maxCameraX);
            return new Vector3(clampedX + offset.x, offset.y, focusZ + offset.z);
        }
    }
}
