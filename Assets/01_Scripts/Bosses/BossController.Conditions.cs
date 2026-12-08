using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [SerializeField] private MeleeHitbox terrainHitbox;
        [Networked] public EncounterCondition SelectedCondition { get; private set; }
        [Networked] public EncounterCondition ActiveCondition { get; private set; }
        [Networked] public EncounterFury Fury { get; private set; }
        [Networked] public int TerrainMask { get; private set; }
        [Networked] public int TerrainStartedTick { get; private set; }
        [Networked] private int TerrainStep { get; set; }
        public bool IsFurious => Fury.Stage == FuryStage.Active;
        public bool IsExhausted => Fury.Stage == FuryStage.Exhausted;
        public float FurySeconds => Mathf.Max(0, Fury.UntilTick - Runner.Tick.Raw) * Runner.DeltaTime;
        public bool TerrainActive => TerrainMask != 0 && EncounterConditionRules.TerrainWindow(Runner.Tick.Raw, TerrainStartedTick,
            Runner.DeltaTime, definition.TerrainWarning, definition.TerrainDuration) == ActionWindow.Active;
        public string ConditionCue => ActiveCondition == EncounterCondition.None ? "" :
            EncounterConditionRules.Name(ActiveCondition) + (IsFurious ? $" · FURIA {FurySeconds:0.0}s · DAÑO −80%" :
            IsExhausted ? $" · AGOTADO {FurySeconds:0.0}s · CONTRAATACA" :
            TerrainMask != 0 ? (TerrainActive ? " · [X] PELIGRO ACTIVO · CRUZ CENTRAL SEGURA" : " · [!] SAL DE LOS SECTORES MARCADOS") :
            ActiveCondition == EncounterCondition.NoAid ? " · SIN CURAS / SIN RESCATES" : "");

        public bool ConfigureCondition(EncounterCondition condition)
        {
            if (condition != EncounterCondition.None) return false;
            if (!HasStateAuthority || EncounterEnabled || Result != AttemptPhase.Preparation ||
                !EncounterConditionRules.Compatible(IsBeast ? 2 : IsExecutioner ? 4 : IsSovereign ? 5 : IsGuardian ? 3 : 1, Difficulty, condition)) return false;
            if (condition == EncounterCondition.UnstableTerrain && (terrainHitbox == null || !EncounterConditionRules.ValidTerrainPattern(definition.TerrainMasks))) return false;
            SelectedCondition = condition; ClearCondition(); return true;
        }
        private void BeginCondition()
        {
            ClearCondition(); ActiveCondition = SelectedCondition;
            if (ActiveCondition == EncounterCondition.UnstableTerrain) BeginTerrainSector();
        }
        private void ClearCondition()
        {
            ActiveCondition = EncounterCondition.None; Fury = default;
            TerrainMask = 0; TerrainStep = 0; TerrainStartedTick = 0;
            if (terrainHitbox != null) terrainHitbox.BeginStrike();
        }
        private void BeginTerrainSector()
        {
            TerrainMask = definition.TerrainMasks[TerrainStep % definition.TerrainMasks.Length];
            TerrainStartedTick = Runner.Tick.Raw; terrainHitbox.BeginStrike();
        }
        private bool UpdateCondition()
        {
            var fury = Fury;
            bool exhausted = fury.Advance(Runner.Tick.Raw, Runner.DeltaTime, definition.FuryExhaustion);
            Fury = fury;
            if (exhausted)
            {
                CancelHazard(); hitbox.BeginStrike(); Target = null; Posture = 0;
                EndCombo();
                Enter(BossState.Idle);
                ScheduleArenaHazards();
            }
            if (ActiveCondition == EncounterCondition.ProlongedFury && Phase == 2 && !InSequence &&
                State != BossState.PhaseTransition && State != BossState.Staggered)
            {
                fury = Fury;
                fury.TryStartPending(Runner.Tick.Raw, Runner.DeltaTime);
                Fury = fury;
            }
            if (ActiveCondition == EncounterCondition.UnstableTerrain &&
                EncounterConditionRules.TerrainWindow(Runner.Tick.Raw, TerrainStartedTick, Runner.DeltaTime, definition.TerrainWarning, definition.TerrainDuration) == ActionWindow.Recovery)
            { TerrainStep++; BeginTerrainSector(); }
            return IsExhausted;
        }
        private void QueueFuryThresholds()
        {
            if (ActiveCondition != EncounterCondition.ProlongedFury) return;
            var fury = Fury;
            // Lethal damage wins; a queued second fury waits through the first exhaustion window.
            fury.ObserveHealth(Health, MaxHealth, IsSovereign && Difficulty == 2);
            Fury = fury;
        }
        private void ResolveTerrain()
        {
            if (!TerrainActive) return;
            for (int i = 0; i < 4; i++) if ((TerrainMask & (1 << i)) != 0)
            {
                terrainHitbox.transform.SetPositionAndRotation(EncounterConditionRules.SectorCenter(i), Quaternion.identity);
                terrainHitbox.ResolveBox(definition.TerrainDamage, EncounterConditionRules.SectorSize);
            }
        }
    }
}
