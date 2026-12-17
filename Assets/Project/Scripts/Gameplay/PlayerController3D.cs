using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using whaleshark.Config;
using whaleshark.Core;

namespace whaleshark.Gameplay
{
    [MovedFrom("WhaleShark.Gameplay")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class PlayerController3D : MonoBehaviour
    {
        [Required] public MoveConfig config;

        [Header("Ground Check")]
        [Tooltip("선택: 별도의 Ground 기준 Transform (방향/위치 커스터마이즈)")] public Transform groundCheck;
        [Tooltip("XZ 평면에서의 박스 가로/세로(깊이) 크기. 0 또는 음수면 콜라이더 기반 자동 계산")] public Vector2 groundBoxSize = new Vector2(0.5f, 0.5f);
        [Range(0f, 0.2f)] public float groundCheckSkin = 0.02f;

        [Header("Options")] public bool rotateTowardsMovement = true;
        [Tooltip("입력 방향으로 도는 속도 (deg/sec)")] public float rotationSpeed = 540f;
        [Tooltip("회전 적용 위한 최소 입력 세기 제곱 (노이즈 방지)")] public float rotateInputThresholdSqr = 0.01f;

        [Header("Debug")] public bool showGroundCheck = true;

        readonly RaycastHit[] groundHits = new RaycastHit[16];
        Rigidbody rb;
        Collider col;
        Transform cameraTransform;
        JumpState jump;
        InputManager input;
        Vector2 moveInput;
        Vector3 lastMoveDir;
        bool jumpHeld;

        public bool IsGrounded => jump.IsGrounded;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            col = GetComponent<Collider>();
            cameraTransform = Camera.main?.transform;
            rb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        void OnDisable()
        {
            lastMoveDir = Vector3.zero;
            ClearInput();
            jump = default;
        }

        void ClearInput()
        {
            moveInput = Vector2.zero;
            jumpHeld = false;
            jump.ClearPress();
        }

        void Update()
        {
            if (input == null && config != null)
                input = InputManager.Instance;
            if (config == null || input == null || !input.CanReadPlayer)
            {
                ClearInput();
                return;
            }

            moveInput = input.MoveInput;
            jumpHeld = input.JumpHeld;
            if (input.JumpPressed)
                jump.RecordPress(Time.timeAsDouble);
        }

        void FixedUpdate()
        {
            if (config == null || Time.timeScale == 0f) return;
            if (input == null || !input.CanReadPlayer) ClearInput();

            bool launch = jump.Step(Time.fixedTimeAsDouble, CheckGrounded(), config.maxJumps,
                config.coyoteTime, config.jumpBufferTime, rb.linearVelocity.y > 0.01f);

            var direction = Vector3.ClampMagnitude(new Vector3(moveInput.x, 0f, moveInput.y), 1f);
            // 카메라의 상하 기울기가 이동 속도와 점프에 영향을 주지 않도록 수평 회전만 적용한다.
            if (cameraTransform != null)
                direction = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f) * direction;

            var velocity = direction * (config.moveSpeed * (IsGrounded ? 1f : config.airControl));
            velocity.y = launch ? 0f : rb.linearVelocity.y;
            if (rb.useGravity)
            {
                float multiplier = velocity.y < 0f ? config.fallMultiplier :
                    velocity.y > 0f && !jumpHeld ? config.lowJumpMultiplier : 1f;
                velocity.y += Physics.gravity.y * (multiplier - 1f) * Time.fixedDeltaTime;
            }
            rb.linearVelocity = velocity;
            if (launch)
                rb.AddForce(Vector3.up * config.jumpPower, ForceMode.Impulse);

            RotateTowardsMovement(direction);
        }

        void RotateTowardsMovement(Vector3 direction)
        {
            if (!rotateTowardsMovement || (rb.constraints & RigidbodyConstraints.FreezeRotationY) != 0)
                return;

            if (direction.sqrMagnitude >= rotateInputThresholdSqr && direction != Vector3.zero)
                lastMoveDir = direction;

            // 첫 이동 입력 전에는 씬에 배치한 방향을 유지한다.
            if (lastMoveDir == Vector3.zero) return;
            var target = Quaternion.LookRotation(lastMoveDir, Vector3.up);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, target, rotationSpeed * Time.fixedDeltaTime));
            rb.angularVelocity = Vector3.zero;
        }

        bool CheckGrounded()
        {
            GetGroundBox(col.bounds, out var origin, out var halfExtents, out var rotation, out var distance);
            int count = Physics.BoxCastNonAlloc(origin, halfExtents, rotation * Vector3.down, groundHits,
                rotation, distance, config.groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                // 시작부터 겹친 벽은 캐스트 반대 방향의 법선을 반환할 수 있다.
                if (hit.distance > 0f && hit.normal.y > 0.01f && hit.collider != col && hit.rigidbody != rb)
                    return true;
            }
            return false;
        }

        void GetGroundBox(Bounds bounds, out Vector3 origin, out Vector3 halfExtents, out Quaternion rotation,
            out float distance)
        {
            float width = groundBoxSize.x <= 0f ? Mathf.Max(0.1f, bounds.size.x - 2f * groundCheckSkin) :
                Mathf.Max(0.05f, groundBoxSize.x - 2f * groundCheckSkin);
            float depth = groundBoxSize.y <= 0f ? Mathf.Max(0.1f, bounds.size.z - 2f * groundCheckSkin) :
                Mathf.Max(0.05f, groundBoxSize.y - 2f * groundCheckSkin);
            float height = Mathf.Clamp(config.groundCheckDist, 0.02f, 0.2f);
            halfExtents = new Vector3(width, height, depth) * 0.5f;
            origin = groundCheck != null ? groundCheck.position :
                new Vector3(bounds.center.x, bounds.min.y + halfExtents.y + groundCheckSkin, bounds.center.z);
            rotation = groundCheck != null ? groundCheck.rotation : Quaternion.identity;

            // 발에 둔 기준점과 바닥이 겹쳐도 끝점은 유지한 채 위에서 검사한다.
            float lift = groundCheck != null ? halfExtents.y + 0.02f : Mathf.Max(0f, 0.02f - groundCheckSkin);
            origin += rotation * Vector3.up * lift;
            distance = config.groundCheckDist + lift + (groundCheck == null ? groundCheckSkin : 0f);
        }

        void OnDrawGizmosSelected()
        {
            if (!showGroundCheck || config == null) return;
            var gizmoCol = col != null ? col : GetComponent<Collider>();
            if (gizmoCol == null) return;

            GetGroundBox(gizmoCol.bounds, out var origin, out var halfExtents, out var rotation, out var distance);
            var previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(origin, rotation, Vector3.one);
            Gizmos.color = IsGrounded ? Color.green : Color.red;
            var end = Vector3.down * distance;
            Gizmos.DrawWireCube(Vector3.zero, halfExtents * 2f);
            Gizmos.DrawWireCube(end, halfExtents * 2f);
            Gizmos.DrawLine(Vector3.zero, end);
            Gizmos.matrix = previous;
        }
    }
}
