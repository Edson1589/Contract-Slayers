using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum HunterButton { Sprint, LightAttack, HeavyAttack, Dodge, Block, Heal, Ability, Interact, Reset, ActionsSuppressed }

    public struct HunterNetworkInput : INetworkInput
    {
        public int Sequence;
        public Vector2 Move;
        public float CameraYaw;
        public NetworkButtons Buttons;
        // Presses survive render frames without a simulation tick, then are consumed once.
        public NetworkButtons Presses;
        public TrainingAttack TestAttack;
    }
}
