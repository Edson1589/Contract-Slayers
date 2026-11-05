namespace ContractSlayers
{
    public sealed class SoloPreparation
    {
        public ContractDefinition Selected { get; private set; }
        public bool Ready { get; private set; }
        public bool Starting { get; private set; }
        public EncounterCondition Condition { get; private set; }
        public void Propose(ContractDefinition contract)
        {
            Selected = contract;
            Condition = contract != null && contract.DifficultyIndex == 2 ? EncounterConditionRules.Legendary(contract.BossNumber) : EncounterCondition.None;
            ResetReady();
        }
        public bool SelectCondition(EncounterCondition condition)
        {
            if (Starting || Selected == null || !Selected.IsAvailable ||
                !EncounterConditionRules.Compatible(Selected.BossNumber, Selected.DifficultyIndex, condition)) return false;
            if (Condition != condition) { Condition = condition; ResetReady(); }
            return true;
        }
        public bool Confirm()
        {
            if (Starting || Selected == null || !Selected.IsAvailable || !EncounterConditionRules.Compatible(Selected.BossNumber, Selected.DifficultyIndex, Condition)) return false;
            Ready = true;
            return true;
        }
        public bool TryStart()
        {
            if (Starting || !Ready || Selected == null || !Selected.IsAvailable || !EncounterConditionRules.Compatible(Selected.BossNumber, Selected.DifficultyIndex, Condition)) return false;
            Starting = true;
            return true;
        }
        public void ResetReady() { Ready = false; Starting = false; }
    }
}
