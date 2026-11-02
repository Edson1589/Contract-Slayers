using UnityEngine;

namespace ContractSlayers
{
    public sealed class RefugeInteraction : MonoBehaviour
    {
        public RefugeService Service;
        public string DisplayName;
        [Min(0.5f)] public float Range = 2.7f;
        public bool IsInRange(Vector3 position) => (position - transform.position).sqrMagnitude <= Range * Range;
    }
}
