using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public struct TemporaryArmor : INetworkStruct
    {
        public TickTimer Expiry;
        public float Integrity;
        public int BreakTick;
        public Vector3 BreakPoint;

        public bool Active(NetworkRunner runner) => Integrity > 0 && !Expiry.ExpiredOrNotRunning(runner);

        public void Raise(NetworkRunner runner, float resistance, float duration)
        {
            Integrity = resistance;
            Expiry = TickTimer.CreateFromSeconds(runner, duration);
        }

        public bool Expire(NetworkRunner runner)
        {
            if (!Expiry.Expired(runner)) return false;
            Integrity = 0;
            Expiry = TickTimer.None;
            return true;
        }

        public void Wear(float amount, int tick, Vector3 position)
        {
            if (Integrity <= 0 || amount <= 0) return;
            Integrity = Mathf.Max(0, Integrity - amount);
            if (Integrity > 0) return;
            BreakTick = tick;
            BreakPoint = position;
        }
    }
}
