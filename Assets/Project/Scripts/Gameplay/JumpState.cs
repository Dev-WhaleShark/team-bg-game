namespace whaleshark.Gameplay
{
    public struct JumpState
    {
        double? pressedAt;
        double? lastGroundedAt;
        bool firstAttempt;
        int jumpsUsed;

        public bool IsGrounded { get; private set; }

        public void RecordPress(double time)
        {
            pressedAt = time;
            firstAttempt = true;
        }

        public void ClearPress()
        {
            pressedAt = null;
            firstAttempt = false;
        }

        // 매 물리 틱에 한 번 호출한다. true일 때만 점프 충격량을 적용한다.
        public bool Step(double time, bool groundDetected, int maxJumps, float coyoteTime, float bufferTime,
            bool isRising = false)
        {
            // 도약 직후의 바닥은 무시하되, 낮은 천장 등으로 검사 범위를 벗어나지 못한 점프도 복구한다.
            IsGrounded = groundDetected && (jumpsUsed == 0 || !isRising);
            if (IsGrounded)
            {
                lastGroundedAt = time;
                jumpsUsed = 0;
            }
            else if (jumpsUsed == 0 && (!lastGroundedAt.HasValue || coyoteTime <= 0f ||
                                        time - lastGroundedAt.Value > coyoteTime))
            {
                // 발판에서 떨어지거나 공중에서 시작하면 지상 점프 한 번을 제외한다.
                jumpsUsed = 1;
            }

            if (!pressedAt.HasValue)
                return false;

            // 버퍼가 0초이거나 물리 틱보다 짧아도 새 입력은 한 번 시도한다.
            bool expired = !firstAttempt && (bufferTime <= 0f || time - pressedAt.Value > bufferTime);
            firstAttempt = false;
            if (expired || maxJumps <= 0)
            {
                ClearPress();
                return false;
            }

            if (jumpsUsed >= maxJumps)
                return false;

            ClearPress();
            jumpsUsed++;
            IsGrounded = false;
            return true;
        }
    }
}
