using System;
using UnityEngine;

namespace DoNotJaywalking.Obstacle
{
    public enum CollectibleType
    {
        Coin,
        Fever,
        ClearWanted
    }

    /// <summary>
    /// 도로 위에 스폰되는 수집 아이템(코인 / 5초 무적 피버 아이템)입니다.
    /// 오브젝트 풀로 재사용되며, 회전·부유 연출로 시인성을 높입니다.
    /// </summary>
    public class CollectibleItem : MonoBehaviour
    {
        [SerializeField] private CollectibleType itemType = CollectibleType.Coin;
        [SerializeField] private int bonusScore = 3;
        [SerializeField] private float feverDuration = 5f;
        [SerializeField] private int wantedReduceAmount = 2; // ClearWanted 아이템: 수배 감소량
        [SerializeField] private float rotateSpeed = 120f;
        [SerializeField] private float bobAmplitude = 0.12f;
        [SerializeField] private float bobSpeed = 3.5f;

        private float baseY;
        private float timeOffset;
        private bool isCollected;
        private Action<CollectibleItem> onDespawn;

        public CollectibleType ItemType => itemType;
        public int BonusScore => bonusScore;
        public float FeverDuration => feverDuration;
        public int WantedReduceAmount => wantedReduceAmount;

        public void Initialize(float spawnY, Action<CollectibleItem> despawnCallback)
        {
            baseY = spawnY;
            timeOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            isCollected = false;
            onDespawn = despawnCallback;
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
            Vector3 pos = transform.position;
            pos.y = baseY + Mathf.Sin(Time.time * bobSpeed + timeOffset) * bobAmplitude;
            transform.position = pos;
        }

        public bool TryCollect()
        {
            if (isCollected) return false;
            isCollected = true;

            if (onDespawn != null)
            {
                onDespawn.Invoke(this);
            }
            else
            {
                Destroy(gameObject);
            }

            return true;
        }
    }
}
