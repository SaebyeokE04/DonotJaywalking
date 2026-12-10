using UnityEngine;

namespace DoNotJaywalking.Map
{
    public enum LaneType
    {
        SafeZone,
        Road,
        Rail,
        River
    }

    /// <summary>
    /// 맵을 구성하는 가로 1줄(행) 타일의 공통 부모 클래스입니다.
    /// 인도, 차도, 기찻길, 강이 모두 이 클래스를 상속받아 일관된 방식으로 생성/회수됩니다.
    /// </summary>
    public abstract class LaneBase : MonoBehaviour
    {
        [SerializeField] protected LaneType laneType = LaneType.SafeZone;

        public LaneType Type => laneType;
        public int RowIndex { get; private set; }

        public virtual void InitLane(int rowIndex, float difficultyFactor)
        {
            RowIndex = rowIndex;
        }

        /// <summary>
        /// 플레이어 뒤로 지나가 풀에 반납되기 전, 이 라인이 소환했던 차량/장애물을 모두 정리합니다.
        /// </summary>
        public virtual void CleanupLane()
        {
        }
    }
}
