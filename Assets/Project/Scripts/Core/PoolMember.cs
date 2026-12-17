using UnityEngine;

namespace whaleshark.Core
{
    // 대여 중인 객체에 소유 정보를 둔다. 외부에서 파괴된 객체를 풀이 계속 참조하지 않는다.
    [AddComponentMenu("")]
    internal sealed class PoolMember : MonoBehaviour
    {
        internal SimplePool owner;
        internal IPoolable callbacks;
        internal bool rented;
        internal uint rentalVersion;
    }
}
