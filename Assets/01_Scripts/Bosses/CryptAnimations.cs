using UnityEngine;

namespace ContractSlayers
{
    public static class CryptAnimations
    {
        public const string ContactEvent = "CryptContact";
        public const string RecoveryEvent = "CryptRecovery";
        public const string PactEvent = "CryptPact";
        public const string CollapseEvent = "CryptCollapse";
        public const string FootEvent = "CryptFoot";
        public const float PactPeak = .64f;
        public const float Collapse = .59f;
        public const float DeathSeconds = 173f / 60f;
        // Travel per loop in authored model heights, including the planted part of each step.
        public const float WalkStride = .85f;
        public const float StrafeStride = .56f;

        internal static int PactImpactTick(int start, float duration, float delta) =>
            start + CombatRules.Ticks(duration * PactPeak, delta);

        public static string AttackClip(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.Combo => "Slash",
            BossPattern.Thrust => "Thrust",
            BossPattern.Overhead => "Overhead",
            BossPattern.Sweep => "Sweep",
            BossPattern.Execution or BossPattern.CryptReplay => step == 0 ? "ExecutionOverhead" : "LinkedSweep",
            BossPattern.CryptFeint => step == 0 ? "DelayedOverhead" : "LinkedSweep",
            BossPattern.CryptRiposte => step == 0 ? "RiposteSlash" : "RiposteThrust",
            BossPattern.CryptStep => "SpectralThrust",
            BossPattern.CryptWave => "WaveCut",
            BossPattern.CryptLegion => "Legion",
            BossPattern.CryptCircle => "Circle",
            BossPattern.CryptEchoes => "Echoes",
            BossPattern.CryptSouls => "Souls",
            BossPattern.CryptHands => "Hands",
            BossPattern.CryptSentence => "Sentence",
            _ => throw new System.ArgumentOutOfRangeException(nameof(pattern), pattern, "Unknown Crypt attack.")
        };

        public static (float Contact, float Recovery) Markers(string name) => name switch
        {
            "Slash" => (.49f, .65f),
            "WaveCut" => (.48f, .66f),
            "RiposteSlash" => (.44f, .63f),
            "Thrust" => (.47f, .63f),
            "RiposteThrust" => (.46f, .64f),
            "SpectralThrust" => (.54f, .68f),
            "Overhead" => (.48f, .65f),
            "ExecutionOverhead" => (.49f, .69f),
            "DelayedOverhead" => (.50f, .66f),
            "Sweep" => (.46f, .68f),
            "LinkedSweep" => (.47f, .68f),
            "EchoSlash" => (.47f, .70f),
            "Sentence" => (.58f, .75f),
            "Legion" => (.45f, .67f),
            "Circle" => (.53f, .73f),
            "Echoes" => (.43f, .63f),
            "Souls" => (.51f, .69f),
            "Hands" => (.49f, .68f),
            _ => (0, 0)
        };

        public static bool Loops(string name) => name is "Idle" or "Walk" or "CombatLeft" or "CombatRight";

        public static float AttackTime(string name, ActionTiming timing, float recovery, int elapsed, float delta,
            float contact, float exit, float reappear)
        {
            int windup = CombatRules.Ticks(timing.Windup, delta);
            if (name == "SpectralThrust" && elapsed < windup)
            {
                int landing = CombatRules.Ticks(reappear, delta);
                return elapsed < landing
                    ? Mathf.Lerp(0, .27f, (float)elapsed / landing)
                    : Mathf.Lerp(.27f, contact, (float)(elapsed - landing) / Mathf.Max(1, windup - landing));
            }
            return MonolithVisuals.AttackTime(timing, recovery, elapsed, delta, contact, exit);
        }
    }
}
