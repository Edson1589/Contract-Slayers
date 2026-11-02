namespace ContractSlayers
{
    public sealed class SoloPreparation
    {
        public ContractDefinition Selected { get; private set; }
        public bool Ready { get; private set; }
        public bool Starting { get; private set; }
        public void Propose(ContractDefinition contract) { Selected = contract; ResetReady(); }
        public bool Confirm()
        {
            if (Starting || Selected == null || !Selected.IsAvailable) return false;
            Ready = true;
            return true;
        }
        public bool TryStart()
        {
            if (Starting || !Ready || Selected == null || !Selected.IsAvailable) return false;
            Starting = true;
            return true;
        }
        public void ResetReady() { Ready = false; Starting = false; }
    }
}
