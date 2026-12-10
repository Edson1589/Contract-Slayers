namespace ContractSlayers
{
    // Values are saved in the local hunter profile.
    public enum RefugeTutorialStep
    {
        Welcome = 0,
        Movement = 1,
        Combat = 2,
        Preparation = 3,
        Record = 4,
        Smith = 5,
        Contracts = 6,
        Ready = 7,
        Completed = 8,
        Skipped = 9
    }

    internal static class RefugeTutorial
    {
        internal static bool IsResolved(RefugeTutorialStep step) =>
            step is RefugeTutorialStep.Completed or RefugeTutorialStep.Skipped;

        internal static bool IsValid(RefugeTutorialStep step) =>
            step >= RefugeTutorialStep.Welcome && step <= RefugeTutorialStep.Skipped;

        internal static bool IsControls(RefugeTutorialStep step) =>
            step is RefugeTutorialStep.Movement or RefugeTutorialStep.Combat;

        internal static RefugeService? Target(RefugeTutorialStep step) => step switch
        {
            RefugeTutorialStep.Preparation => RefugeService.Preparation,
            RefugeTutorialStep.Record => RefugeService.Record,
            RefugeTutorialStep.Smith => RefugeService.Smith,
            RefugeTutorialStep.Contracts => RefugeService.Contracts,
            _ => null
        };

        internal static RefugeTutorialStep Advance(RefugeTutorialStep step, bool confirmed, RefugeService? nearby)
        {
            bool advance = IsControls(step) ? confirmed : nearby.HasValue && Target(step) == nearby;
            return advance ? step + 1 : step;
        }
    }
}
