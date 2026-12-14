using System;
using UnityEngine;

namespace DoNotJaywalking.Obstacle
{
    /// <summary>
    /// 강 위를 떠다니는 통나무 발판입니다.
    /// 플레이어를 자식으로 붙이는(SetParent) 대신 VelocityX와 Collider.bounds를 제공해
    /// 스케일 왜곡 없이 안정적으로 탑승/하차할 수 있게 합니다.
    /// </summary>
    public class LogMover : MonoBehaviour
    {
        [SerializeField] private float speed = 2.5f;
        [SerializeField] private int direction = 1;
        [SerializeField] private float despawnX = 17f;

        private Collider logCollider;
        private Action<LogMover> onDespawn;

        public float Speed => speed;
        public int Direction => direction;
        public float VelocityX => direction * speed;

        public void SetSpeed(float newSpeed)
        {
            speed = Mathf.Max(0.5f, newSpeed);
        }

        public float GetHalfWidth()
        {
            if (logCollider != null)
                return logCollider.bounds.extents.x;

            return Mathf.Abs(transform.lossyScale.x) * 0.5f;
        }

        private void Awake()
        {
            logCollider = GetComponentInChildren<Collider>();
        }

        public void Initialize(float moveSpeed, int moveDirection, float despawnLimitX, Action<LogMover> despawnCallback = null)
        {
            speed = moveSpeed;
            direction = moveDirection >= 0 ? 1 : -1;
            despawnX = Mathf.Abs(despawnLimitX);
            onDespawn = despawnCallback;
        }

        private void Update()
        {
            transform.Translate(Vector3.right * (direction * speed * Time.deltaTime), Space.World);

            if ((direction > 0 && transform.position.x > despawnX) ||
                (direction < 0 && transform.position.x < -despawnX))
            {
                if (onDespawn != null)
                {
                    onDespawn.Invoke(this);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }

        /// <summary>
        /// 월드 X 좌표가 이 통나무 발판 위(여유 마진 포함)에 있는지 판정합니다.
        /// </summary>
        public bool ContainsX(float worldX, float forgivenessMargin = 0.25f)
        {
            if (logCollider != null)
            {
                Bounds bounds = logCollider.bounds;
                return worldX >= bounds.min.x - forgivenessMargin &&
                       worldX <= bounds.max.x + forgivenessMargin;
            }

            float halfWidth = Mathf.Abs(transform.lossyScale.x) * 0.5f;
            return Mathf.Abs(worldX - transform.position.x) <= halfWidth + forgivenessMargin;
        }

        /// <summary>
        /// 통나무 가장자리에 아슬아슬하게 걸쳤을 때 발이 허공에 뜨지 않도록
        /// 통나무 안쪽 칸(슬롯)으로 깔끔하게 X 좌표를 정렬해 반환합니다.
        /// </summary>
        public float GetSnappedWorldX(float worldX)
        {
            float halfWidth = logCollider != null
                ? logCollider.bounds.extents.x
                : Mathf.Abs(transform.lossyScale.x) * 0.5f;

            float maxOffset = Mathf.Max(0f, halfWidth - 0.45f);
            float offset = Mathf.Clamp(worldX - transform.position.x, -maxOffset, maxOffset);

            if (maxOffset >= 0.9f)
            {
                float maxSlot = Mathf.Floor(maxOffset);
                offset = Mathf.Clamp(Mathf.Round(offset), -maxSlot, maxSlot);
            }

            return transform.position.x + offset;
        }
    }
}
