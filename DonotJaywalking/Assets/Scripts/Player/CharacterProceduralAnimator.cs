using UnityEngine;

namespace DoNotJaywalking.Player
{
    /// <summary>
    /// Kenney Blocky Character의 본(arm/leg)과 전체 모델 스쿼시·스트레치(Squash & Stretch)를
    /// 코드로 제어해 위에서 내려다보는 카메라에서도 생동감 있는 점프/대기 애니메이션을 연출합니다.
    /// </summary>
    public class CharacterProceduralAnimator : MonoBehaviour
    {
        [Header("Bone Pose Settings")]
        [SerializeField] private float armDownAngleZ = 72f;   // T-포즈 팔 내리기 각도
        [SerializeField] private float jumpSwingAngle = 60f;  // 점프 시 팔·다리 스윙 각도

        [Header("Squash & Stretch (길 건너 친구들 스타일 탄력 연출)")]
        [SerializeField] private float idleBounceSpeed = 4.5f;
        [SerializeField] private float idleBounceAmount = 0.06f;

        private Transform characterModel;
        private Vector3 characterBaseScale = Vector3.one;
        private Quaternion characterBaseRot = Quaternion.identity;

        private Transform armLeft;
        private Transform armRight;
        private Transform legLeft;
        private Transform legRight;

        private Quaternion armLeftBaseRot;
        private Quaternion armRightBaseRot;
        private Quaternion legLeftBaseRot;
        private Quaternion legRightBaseRot;

        private bool initialized;
        private bool isJumping;
        private int stepSign = 1;
        private float jumpPhase;
        private float landSquashTimer;

        public void Initialize(Transform visualRoot)
        {
            if (visualRoot == null) return;

            // visualModel의 첫 번째 자식(character-female-e)을 대상으로 스쿼시·스트레치 적용
            // (PlayerController의 피버 스케일 연출과 충돌하지 않게 분리!)
            characterModel = visualRoot.childCount > 0 ? visualRoot.GetChild(0) : visualRoot;
            characterBaseScale = characterModel.localScale;
            characterBaseRot = characterModel.localRotation;

            armLeft = FindChildRecursive(visualRoot, "arm-left");
            armRight = FindChildRecursive(visualRoot, "arm-right");
            legLeft = FindChildRecursive(visualRoot, "leg-left");
            legRight = FindChildRecursive(visualRoot, "leg-right");

            if (armLeft != null) armLeftBaseRot = armLeft.localRotation;
            if (armRight != null) armRightBaseRot = armRight.localRotation;
            if (legLeft != null) legLeftBaseRot = legLeft.localRotation;
            if (legRight != null) legRightBaseRot = legRight.localRotation;

            initialized = true;
        }

        public void OnJumpStart()
        {
            isJumping = true;
            jumpPhase = 0f;
            landSquashTimer = 0f;
            stepSign = -stepSign;
        }

        public void OnJumpLand()
        {
            isJumping = false;
            landSquashTimer = 0.14f;
        }

        private void LateUpdate()
        {
            if (!initialized) return;

            float targetLegX = 0f;
            float targetArmX = 0f;
            float armRaiseZ = 0f;
            Vector3 scaleMultiplier = Vector3.one;

            if (isJumping)
            {
                jumpPhase = Mathf.Min(1f, jumpPhase + Time.deltaTime * 8.5f);
                float arc = Mathf.Sin(jumpPhase * Mathf.PI);

                targetLegX = arc * jumpSwingAngle * stepSign;
                targetArmX = -arc * jumpSwingAngle * stepSign;
                armRaiseZ = arc * 30f;

                // 공중에서 위로 쭉 늘어나는 스트레치
                float stretchY = 1f + arc * 0.25f;
                float squeezeXZ = 1f - arc * 0.14f;
                scaleMultiplier = new Vector3(squeezeXZ, stretchY, squeezeXZ);
            }
            else if (landSquashTimer > 0f)
            {
                landSquashTimer = Mathf.Max(0f, landSquashTimer - Time.deltaTime);
                float squashArc = Mathf.Sin((landSquashTimer / 0.14f) * Mathf.PI);

                // 착지 순간 쫀득하게 납작 눌렸다 튕겨 오르는 스쿼시
                float squashY = 1f - squashArc * 0.24f;
                float expandXZ = 1f + squashArc * 0.20f;
                scaleMultiplier = new Vector3(expandXZ, squashY, expandXZ);
            }
            else
            {
                // 대기 중 귀엽게 통통 숨 쉬는 바운스
                float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * idleBounceSpeed);
                float idleY = 1f + breath * idleBounceAmount;
                float idleXZ = 1f - breath * (idleBounceAmount * 0.4f);
                scaleMultiplier = new Vector3(idleXZ, idleY, idleXZ);
                targetArmX = (breath - 0.5f) * 14f;
            }

            if (characterModel != null)
            {
                Vector3 desiredScale = Vector3.Scale(characterBaseScale, scaleMultiplier);
                characterModel.localScale = Vector3.Lerp(characterModel.localScale, desiredScale, Time.deltaTime * 26f);

                // 점프할 때 뒤뚱뒤뚱 귀엽게 좌우로 기울어지는 워들(Waddle) 연출
                float waddleZ = isJumping ? Mathf.Sin(jumpPhase * Mathf.PI) * 14f * stepSign : 0f;
                float forwardLeanX = isJumping ? Mathf.Sin(jumpPhase * Mathf.PI) * 16f : 0f;
                Quaternion desiredRot = characterBaseRot * Quaternion.Euler(forwardLeanX, 0f, waddleZ);
                characterModel.localRotation = Quaternion.Slerp(characterModel.localRotation, desiredRot, Time.deltaTime * 26f);
            }

            float lerpSpeed = Time.deltaTime * 28f;

            if (armLeft != null)
            {
                Quaternion desired = armLeftBaseRot * Quaternion.Euler(targetArmX, 0f, (armDownAngleZ - armRaiseZ));
                armLeft.localRotation = Quaternion.Slerp(armLeft.localRotation, desired, lerpSpeed);
            }

            if (armRight != null)
            {
                Quaternion desired = armRightBaseRot * Quaternion.Euler(-targetArmX, 0f, -(armDownAngleZ - armRaiseZ));
                armRight.localRotation = Quaternion.Slerp(armRight.localRotation, desired, lerpSpeed);
            }

            if (legLeft != null)
            {
                Quaternion desired = legLeftBaseRot * Quaternion.Euler(targetLegX, 0f, 0f);
                legLeft.localRotation = Quaternion.Slerp(legLeft.localRotation, desired, lerpSpeed);
            }

            if (legRight != null)
            {
                Quaternion desired = legRightBaseRot * Quaternion.Euler(-targetLegX, 0f, 0f);
                legRight.localRotation = Quaternion.Slerp(legRight.localRotation, desired, lerpSpeed);
            }
        }

        private Transform FindChildRecursive(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == targetName) return child;

                Transform found = FindChildRecursive(child, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
