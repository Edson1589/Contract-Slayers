using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public struct TreeAllocation : INetworkStruct
    {
        // Two bits per node keep the confirmed configuration inside Fusion's RPC budget.
        public ulong Bits;
        public int Rank(int node) => node >= 0 && node < 20 ? (int)((Bits >> (node * 2)) & 3) : 0;
        public void Set(int node, int rank) => Bits = (Bits & ~(3UL << (node * 2))) | ((ulong)rank << (node * 2));
    }

    public static class UpgradeTreeRules
    {
        public const int ActiveCap = 30;
        public static readonly string[] Ids = { "O1", "O2", "O3", "O4", "O5", "D1", "D2", "D3", "D4", "D5", "M1", "M2", "M3", "M4", "M5", "H1", "H2", "H3", "H4", "H5" };
        public static readonly string[] Names = { "Filo diestro", "Golpe decisivo", "Quebraguardias", "Remate de oficio", "Réplica afilada", "Fortaleza", "Temple", "Guardia firme", "Reponerse", "Desvío firme", "Fondo", "Paso ligero", "Respiración", "Paso medido", "Vuelta al ritmo", "Ritmo interior", "Canalizar", "Reserva táctica", "Pulso atento", "Técnica concentrada" };
        public static readonly string[] Branches = { "Ofensiva", "Defensa", "Movilidad y resistencia", "Habilidades especiales" };
        public static readonly string[] Effects = { "+3% daño ligero", "+4% daño pesado", "+7% postura pesada", "+8% daño del tercer ligero", "+8% primer golpe tras parry/esquiva (2 s)", "+6% vida base", "+2% mitigación", "−5% coste de bloqueo", "−0,20 s rotura de guardia", "+12% postura de parry", "+5% resistencia máxima", "+2% velocidad", "+6% regeneración", "−10% coste de esquiva", "+6 resistencia tras esquiva, cada 4 s", "−5% enfriamiento", "+3% magnitud de técnica", "+3 resistencia al activar", "+0,5 s ventana de uso", "+4% magnitud de técnica" };
        public static int MaxRank(int node) => node % 5 < 3 ? 2 : 1;
        public static int Cost(int node) => node % 5 < 2 ? 1 : 2;
        public static int Spent(TreeAllocation tree)
        {
            int total = 0;
            for (int i = 0; i < 20; i++) total += tree.Rank(i) * Cost(i);
            return total;
        }
        public static bool Prerequisites(TreeAllocation tree, int node)
        {
            int root = node / 5 * 5;
            return (node % 5) switch
            {
                2 => tree.Rank(root + (root == 10 ? 0 : 1)) == 2,
                3 => tree.Rank(root + (root == 10 ? 1 : 0)) == 2,
                4 => tree.Rank(root + 2) >= 1 && tree.Rank(root + 3) == 1,
                _ => true
            };
        }
        public static string Requirement(int node)
        {
            int root = node / 5 * 5;
            return (node % 5) switch
            {
                2 => Ids[root + (root == 10 ? 0 : 1)] + " R2",
                3 => Ids[root + (root == 10 ? 1 : 0)] + " R2",
                4 => Ids[root + 2] + " R1 + " + Ids[root + 3] + " R1",
                _ => "Entrada"
            };
        }
        public static bool Valid(TreeAllocation tree, int credited)
        {
            if ((tree.Bits >> 40) != 0 || credited < 0 || Spent(tree) > Math.Min(credited, ActiveCap)) return false;
            for (int i = 0; i < 20; i++)
                if (tree.Rank(i) > MaxRank(i) || tree.Rank(i) > 0 && !Prerequisites(tree, i)) return false;
            return true;
        }
        public static float Magnitude(TreeAllocation tree) => 1 + .03f * tree.Rank(16) + .04f * tree.Rank(19);
        public static float Cooldown(TreeAllocation tree) => Mathf.Max(.9f, 1 - .05f * tree.Rank(15));
        public static float UsageExtension(TreeAllocation tree) => .5f * tree.Rank(18);
        public static float Damage(TreeAllocation tree, int sword, HunterAction action, bool reactive, bool ash, bool parry, bool impulso, bool heath = false, bool zarpazo = false, bool juramento = false)
        {
            float bonus = .04f * sword + (CombatRules.IsLight(action) ? .03f * tree.Rank(0) : action == HunterAction.Heavy ? .04f * tree.Rank(1) : 0);
            if (action == HunterAction.Light3) bonus += .08f * tree.Rank(3);
            if (reactive) bonus += .08f * tree.Rank(4);
            if (ash) bonus += parry ? .06f : -.02f;
            if (impulso) bonus += .20f * Magnitude(tree);
            if (heath && reactive && !parry) bonus += .08f;
            if (zarpazo) bonus += .18f * Magnitude(tree);
            if (juramento) bonus += .15f * Magnitude(tree);
            return 1 + Mathf.Min(.30f, bonus);
        }
        public static float DodgeCostMultiplier(TreeAllocation tree, bool heath) => Mathf.Clamp(1 - .10f * tree.Rank(13) + (heath ? .05f : 0), .90f, 1.05f);
        public static float MaxStamina(float basis, TreeAllocation tree) => basis * (1 + Mathf.Min(.10f, .05f * tree.Rank(10)));
        public static float Posture(TreeAllocation tree, float basis, bool heavy, bool replica, bool corte = false, bool crypt = false, bool finalRecovery = false, int gauntlets = 0, bool juramento = false) =>
            basis * (1 + Mathf.Min(.35f, (heavy ? .07f * tree.Rank(2) + .03f * gauntlets + (crypt ? (finalRecovery ? .08f : -.03f) : 0) : 0) + (juramento ? .15f * Magnitude(tree) : 0))) +
            (replica ? 16 * Magnitude(tree) : corte && heavy ? 18 * Magnitude(tree) : 0);
        public static float Block(TreeAllocation tree, int shield, bool challenge, bool monolith = false, bool wave = false) =>
            Mathf.Max(.65f, (1 - .05f * shield - .05f * tree.Rank(7) + (monolith ? (wave ? -.08f : .04f) : 0)) * (challenge ? 1 - .20f * Magnitude(tree) : 1));
        public static float Mitigation(TreeAllocation tree, bool bastion = false, int armor = 0, bool ruinArea = false) =>
            Mathf.Min(.12f, .02f * tree.Rank(6) + .02f * Mathf.Clamp(armor, 0, 2) + (ruinArea ? .04f : 0) + (bastion ? .08f * Magnitude(tree) : 0));
        public static float Speed(TreeAllocation tree, int boots, bool ruin) => 1 + Mathf.Min(.07f, .02f * tree.Rank(11) + .015f * Mathf.Clamp(boots, 0, 2) - (ruin ? .02f : 0));
        public static float FlaskFraction(int rank) => .40f + .04f * Mathf.Clamp(rank, 0, 1);
    }
}
