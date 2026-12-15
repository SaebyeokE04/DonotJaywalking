using System;
using UnityEngine;

namespace DoNotJaywalking.Obstacle
{
    /// <summary>
    /// 차선 방향(+1 또는 -1)으로 일정 속도로 이동하며 화면 밖으로 나가면 회수/삭제됩니다.
    /// Day 2에서 오브젝트 풀링을 붙일 때 OnDespawn 콜백만 연결하면 바로 재사용됩니다.
    /// </summary>
    public class VehicleMover : MonoBehaviour
    {
        [SerializeField] private float speed = 5f;
        [SerializeField] private int direction = 1; // +1: 오른쪽, -1: 왼쪽
        [SerializeField] private float despawnX = 16f;
        [SerializeField] private string deathReason = "교통사고";
        [SerializeField] private bool ignoreTrafficLight;
        [SerializeField] private float resumeGraceDuration = 0.3f; // 신호 출발 직후 피격 유예 시간

        private Action<VehicleMover> onDespawn;
        private Collider vehicleCollider;
        private bool isStopped;
        private bool isBlockedByAhead;
        private float resumeGraceTimer;

        public float Speed => speed;
        public string DeathReason => deathReason;
        public bool IsPolice => ignoreTrafficLight;
        public bool IsStopped => isStopped || isBlockedByAhead;
        public bool IsLethal => !IsStopped && resumeGraceTimer <= 0f;

        private void Awake()
        {
            vehicleCollider = GetComponentInChildren<Collider>();
        }

        public float GetHalfLengthX()
        {
            if (vehicleCollider != null)
                return vehicleCollider.bounds.extents.x;

            return Mathf.Abs(transform.lossyScale.z) * 0.5f;
        }

        public void SetSpeed(float newSpeed)
        {
            speed = Mathf.Max(0.5f, newSpeed);
        }

        public void SetBlockedByAhead(bool blocked)
        {
            if (isBlockedByAhead && !blocked && !isStopped)
            {
                resumeGraceTimer = resumeGraceDuration;
            }
            isBlockedByAhead = blocked;
        }

        public void SetStopped(bool stopped)
        {
            // 긴급 출동 경찰차 등은 신호등 정지 신호를 무시하고 그대로 돌진!
            if (stopped && ignoreTrafficLight) return;

            // 정차 상태에서 다시 출발하는 순간 0.3초 피격 유예 시간 부여
            if (isStopped && !stopped)
            {
                resumeGraceTimer = resumeGraceDuration;
            }

            isStopped = stopped;
        }

        public void Initialize(float moveSpeed, int moveDirection, float despawnLimitX, Action<VehicleMover> despawnCallback = null)
        {
            speed = moveSpeed;
            direction = moveDirection >= 0 ? 1 : -1;
            despawnX = Mathf.Abs(despawnLimitX);
            onDespawn = despawnCallback;
            isStopped = false;
            isBlockedByAhead = false;
            // 경찰차 스폰 직후 0.3초 피격 유예 시간 부여
            resumeGraceTimer = ignoreTrafficLight ? resumeGraceDuration : 0f;

            // 진행 방향에 맞춰 차량 회전
            transform.rotation = Quaternion.LookRotation(Vector3.right * direction, Vector3.up);
        }

        private void Update()
        {
            if (IsStopped) return;

            if (resumeGraceTimer > 0f)
            {
                resumeGraceTimer = Mathf.Max(0f, resumeGraceTimer - Time.deltaTime);
            }

            transform.Translate(Vector3.right * (direction * speed * Time.deltaTime), Space.World);

            if ((direction > 0 && transform.position.x > despawnX) ||
                (direction < 0 && transform.position.x < -despawnX))
            {
                ForceDespawn();
            }
        }

        public void ForceDespawn()
        {
            if (onDespawn != null)
            {
                Action<VehicleMover> callback = onDespawn;
                onDespawn = null;
                callback.Invoke(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
