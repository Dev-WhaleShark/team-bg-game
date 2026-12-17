using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace whaleshark.Config
{
    [MovedFrom("WhaleShark.Config")]
    [CreateAssetMenu(menuName = "WhaleShark/Config/MoveConfig")]
    public class MoveConfig : ScriptableObject
    {
        [Header("Movement")]
        [MinValue(0f), Tooltip("초당 이동 거리")]
        public float moveSpeed = 6f;

        [MinValue(0f), Tooltip("점프할 때 적용할 위쪽 충격량입니다. 질량의 영향을 받습니다.")]
        public float jumpPower = 7f;

        [MinValue(0f), Tooltip("공중에서 적용할 이동 속도 배율")]
        public float airControl = 0.8f;

        [Header("Ground Check")]
        [ValidateInput(nameof(HasGroundLayer), "바닥으로 사용할 레이어를 선택하세요.")]
        public LayerMask groundMask = ~0;

        [MinValue(0.001f), Tooltip("발밑의 바닥을 검사할 거리")]
        public float groundCheckDist = 0.1f;

        [MinValue(0f), Tooltip("발판에서 벗어난 뒤 지상 점프가 가능한 시간(초)")]
        public float coyoteTime = 0.1f;

        [Header("Jump")]
        [MinValue(0f), Tooltip("착지 전 누른 점프를 보관할 시간(초). 0이면 다음 물리 틱에서 한 번만 시도합니다.")]
        public float jumpBufferTime = 0.1f;

        [MinValue(0), Tooltip("지상 점프를 포함한 최대 횟수입니다. 0이면 점프할 수 없습니다.")]
        public int maxJumps = 1;

        [MinValue(0f), Tooltip("낙하 중 중력 배율")]
        public float fallMultiplier = 2.5f;

        [MinValue(0f), Tooltip("상승 중 점프 버튼을 놓았을 때의 중력 배율")]
        public float lowJumpMultiplier = 2f;

        static bool HasGroundLayer(LayerMask mask) => mask.value != 0;
    }
}
