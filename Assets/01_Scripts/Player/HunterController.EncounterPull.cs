using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterController
    {
        [Networked] private Vector3 EncounterPull { get; set; }
        [Networked] private TickTimer EncounterPullExpiry { get; set; }
        private Vector3 EncounterPullVelocity => EncounterPullExpiry.ExpiredOrNotRunning(Runner) ? Vector3.zero : EncounterPull;
        internal Vector3 VisualEncounterPull => EncounterPullExpiry.TargetTick is int tick && VisualTime < tick * Runner.DeltaTime
            ? EncounterPull : Vector3.zero;

        internal void ApplyEncounterPull(Vector3 velocity)
        {
            if (!HasStateAuthority) return;
            EncounterPull = velocity;
            EncounterPullExpiry = velocity == Vector3.zero ? TickTimer.None : TickTimer.CreateFromTicks(Runner, 2);
        }
    }
}
