using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum ElementalShape { Box, Disc, Column, Trail, Wave }

    // A tick-addressed area or travelling effect. The caller supplies damage and a shared strike registry.
    public struct ElementalVolume : INetworkStruct
    {
        public Vector3 Origin;
        public Vector3 Destination;
        public Quaternion Rotation;
        public Vector2 Size;
        public int StartTick;
        public int EndTick;
        public ElementalShape Shape;

        public bool Active(int tick) => tick >= StartTick && tick < EndTick;
        public Vector3 Position(int tick) =>
            Vector3.Lerp(Origin, Destination, Mathf.Clamp01((float)(tick - StartTick + 1) / Mathf.Max(1, EndTick - StartTick)));

        public void Resolve(MeleeHitbox hitbox, AttackDefinition attack, int tick, System.Action<HunterController> onHunterHit = null)
        {
            if (!Active(tick)) return;
            var from = Position(tick - 1);
            var to = Position(tick);
            hitbox.transform.SetPositionAndRotation((from + to) * .5f, Rotation);
            if (Shape is ElementalShape.Disc or ElementalShape.Column) hitbox.ResolveDisc(attack, Size.x * .5f, onHunterHit);
            else hitbox.ResolveBox(attack, new Vector2(Size.x, Size.y + Vector3.Distance(from, to)));
        }
    }
}
