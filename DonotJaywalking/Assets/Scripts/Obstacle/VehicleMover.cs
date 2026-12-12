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

        private Action<VehicleMover> onDespawn;
        private bool isStopped;

        public string DeathReason => deathReason;
        public bool IsStopped => isStopped;

        public void SetStopped(bool stopped)
        {
            // 긴급 출동 경찰차 등은 신호등 정지 신호를 무시하고 그대로 돌진!
            if (stopped && ignoreTrafficLight) return;
            isStopped = stopped;
        }

        public void Initialize(float moveSpeed, int moveDirection, float despawnLimitX, Action<VehicleMover> despawnCallback = null)
        {
            speed = moveSpeed;
            direction = moveDirection >= 0 ? 1 : -1;
            despawnX = Mathf.Abs(despawnLimitX);
            onDespawn = despawnCallback;
            isStopped = false;

            // 진행 방향에 맞춰 차량 회전
            transform.rotation = Quaternion.LookRotation(Vector3.right * direction, Vector3.up);
        }

        private void Update()
        {
            if (isStopped) return;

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
