using UnityEngine;

namespace ContractSlayers
{
    public static class CombatWeakPoint
    {
        public static bool Touches(BoxCollider box, Vector3 origin, Vector3 facing, float arc, float reach, out Vector3 contact)
        {
            contact = box.ClosestPoint(origin);
            Vector3 offset = contact - origin;
            return offset.sqrMagnitude <= reach * reach && CombatRules.InArc(facing, offset, arc) &&
                Vector3.Dot(origin - box.transform.TransformPoint(box.center), box.transform.forward) > 0;
        }
    }
}
