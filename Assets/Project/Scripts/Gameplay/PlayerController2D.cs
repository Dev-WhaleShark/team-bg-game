using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using whaleshark.Config;
using whaleshark.Core;

namespace whaleshark.Gameplay
{
    [MovedFrom("WhaleShark.Gameplay")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class PlayerController2D : MonoBehaviour
    {
        [Required] public MoveConfig config;

        [Header("Ground Check")]
        public Transform groundCheck; // 선택: 별도의 Ground 기준 Transform
        public Vector2 groundBoxSize = new Vector2(0.5f, 0.1f); // 0 또는 음수면 자동 계산
        [Range(0f, 0.2f)] public float groundCheckSkin = 0.02f;

        [Header("Debug")]
        public bool showGroundCheck = true;

        readonly RaycastHit2D[] groundHits = new RaycastHit2D[16];
        Rigidbody2D rb;
        Collider2D col;
        JumpState jump;
        InputManager input;
        float moveX;
        bool jumpHeld;

        public bool IsGrounded => jump.IsGrounded;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
        }

        void OnDisable()
        {
            ClearInput();
            jump = default;
        }

        void ClearInput()
        {
            moveX = 0f;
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

            moveX = input.MoveInput.x;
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

            float speed = moveX * config.moveSpeed * (IsGrounded ? 1f : config.airControl);
            float vertical = launch ? 0f : rb.linearVelocity.y;
            float multiplier = vertical < 0f ? config.fallMultiplier :
                vertical > 0f && !jumpHeld ? config.lowJumpMultiplier : 1f;
            vertical += Physics2D.gravity.y * rb.gravityScale * (multiplier - 1f) * Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(speed, vertical);
            if (launch)
                rb.AddForce(Vector2.up * config.jumpPower, ForceMode2D.Impulse);

            if (Mathf.Abs(moveX) > 0.01f)
            {
                var scale = transform.localScale;
                scale.x = Mathf.Abs(scale.x) * Mathf.Sign(moveX);
                transform.localScale = scale;
            }
        }

        bool CheckGrounded()
        {
            GetGroundBox(col.bounds, out var origin, out var size, out var angle, out var distance);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(config.groundMask);
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * Vector3.down;
            int count = Physics2D.BoxCast(origin, size, angle, direction, filter, groundHits, distance);
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                // 시작부터 겹친 벽은 캐스트 반대 방향의 법선을 반환할 수 있다.
                if (hit.distance > 0f && hit.normal.y > 0.01f && hit.collider != col && hit.rigidbody != rb)
                    return true;
            }
            return false;
        }

        void GetGroundBox(Bounds bounds, out Vector3 origin, out Vector2 size, out float angle, out float distance)
        {
            size = groundBoxSize;
            if (size.x <= 0f || size.y <= 0f)
                size = new Vector2(Mathf.Max(0.1f, bounds.size.x - 2f * groundCheckSkin),
                    Mathf.Clamp(config.groundCheckDist, 0.02f, 0.2f));
            else
                size.x = Mathf.Max(0.05f, size.x - 2f * groundCheckSkin);

            origin = groundCheck != null ? groundCheck.position :
                new Vector3(bounds.center.x, bounds.min.y + size.y * 0.5f + groundCheckSkin, transform.position.z);
            angle = groundCheck != null ? groundCheck.eulerAngles.z : 0f;

            // 발에 둔 기준점과 바닥이 겹쳐도 끝점은 유지한 채 위에서 검사한다.
            float lift = groundCheck != null ? size.y * 0.5f + 0.02f : Mathf.Max(0f, 0.02f - groundCheckSkin);
            origin += Quaternion.Euler(0f, 0f, angle) * Vector3.up * lift;
            distance = config.groundCheckDist + lift + (groundCheck == null ? groundCheckSkin : 0f);
        }

        void OnDrawGizmosSelected()
        {
            if (!showGroundCheck || config == null) return;
            var gizmoCol = col != null ? col : GetComponent<Collider2D>();
            if (gizmoCol == null) return;

            GetGroundBox(gizmoCol.bounds, out var origin, out var size, out var angle, out var distance);
            var previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(origin, Quaternion.Euler(0f, 0f, angle), Vector3.one);
            Gizmos.color = IsGrounded ? Color.green : Color.red;
            var end = Vector3.down * distance;
            var box = new Vector3(size.x, size.y, 0.01f);
            Gizmos.DrawWireCube(Vector3.zero, box);
            Gizmos.DrawWireCube(end, box);
            Gizmos.DrawLine(Vector3.zero, end);
            Gizmos.matrix = previous;
        }
    }
}
