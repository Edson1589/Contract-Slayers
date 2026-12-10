using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class ExpeditionHud
    {
        private RefugeTutorialStep tutorialStep;
        private bool tutorialLoaded, tutorialActive;
        private RefugeInteraction visitedStation;
        private RefugeTutorialStep visitedStep;
        private float visitNoticeUntil;

        internal HunterInput Controls => input;

        private bool CanUseTutorial => session.IsRefuge && !session.Busy && !session.CountingDown && session.Progression != null;
        private static bool IsTutorialPage(ExpeditionScreen value) =>
            value is ExpeditionScreen.TutorialWelcome or ExpeditionScreen.TutorialComplete;

        private void LoadTutorial()
        {
            if (tutorialLoaded || session.Progression == null) return;
            var profile = session.Progression.Profile;
            tutorialStep = RefugeTutorial.IsValid(profile.TutorialStep) ? profile.TutorialStep : RefugeTutorialStep.Welcome;
            tutorialActive = !profile.TutorialResolved && !RefugeTutorial.IsResolved(tutorialStep);
            tutorialLoaded = true;
        }

        private void TutorialPauseActions()
        {
            LoadTutorial();
            bool canResume = !tutorialActive && tutorialStep != RefugeTutorialStep.Welcome && !RefugeTutorial.IsResolved(tutorialStep);
            Action(2, tutorialActive ? "Reiniciar tutorial" : canResume ? "Retomar tutorial" : "Repetir tutorial", () =>
            {
                if (!CanUseTutorial) return;
                tutorialActive = true;
                if (canResume) Show(ExpeditionScreen.None);
                else
                {
                    tutorialStep = RefugeTutorialStep.Welcome;
                    visitedStation = null;
                    OpenPage(ExpeditionScreen.TutorialWelcome);
                }
            }, CanUseTutorial);
            if (tutorialActive) Action(3, "Omitir tutorial", SkipTutorial, CanUseTutorial, UiSound.Cancel);
        }

        private void StartTutorial()
        {
            if (!CanUseTutorial) return;
            visitedStation = null;
            SaveTutorialStep(RefugeTutorialStep.Movement);
            Show(ExpeditionScreen.None);
        }

        private void SkipTutorial()
        {
            if (!CanUseTutorial) return;
            SaveTutorialStep(RefugeTutorialStep.Skipped);
            tutorialActive = false;
            if (screen == ExpeditionScreen.TutorialWelcome) GoBack();
            else Show(ExpeditionScreen.None);
        }

        private void CompleteTutorial(bool openContracts)
        {
            if (!CanUseTutorial) return;
            SaveTutorialStep(RefugeTutorialStep.Completed);
            tutorialActive = false;
            Show(openContracts ? ExpeditionScreen.Contracts : ExpeditionScreen.None);
        }

        private void SaveTutorialStep(RefugeTutorialStep step)
        {
            tutorialStep = step;
            if (!session.Progression.TrySaveTutorial(step, out string error))
                feedback?.Notify(UiSound.Error, "No se pudo guardar el tutorial. " + error);
        }

        private void UpdateTutorial(bool hunterReady)
        {
            if (!hunterReady || !CanUseTutorial)
            {
                visitedStation = null;
                presentation?.HideTutorialHud();
                return;
            }
            LoadTutorial();
            if (!tutorialActive)
            {
                presentation?.HideTutorialHud();
                return;
            }
            if (tutorialStep == RefugeTutorialStep.Welcome)
            {
                if (screen is ExpeditionScreen.None or ExpeditionScreen.Room) OpenPage(ExpeditionScreen.TutorialWelcome);
                return;
            }
            if (tutorialStep == RefugeTutorialStep.Ready)
            {
                if (screen == ExpeditionScreen.None) Show(ExpeditionScreen.TutorialComplete);
                return;
            }

            if (visitedStation != null && Time.unscaledTime < visitNoticeUntil)
            {
                if (screen == ExpeditionScreen.None) presentation?.RenderTutorialHud(visitedStep, visitedStation, visited: true);
                return;
            }
            visitedStation = null;

            var target = RefugeTutorial.Target(tutorialStep);
            var station = target.HasValue ? session.FindRefugeStation(target.Value) : null;
            RefugeService? nearby = station != null && station.IsInRange(session.Hunter.transform.position) ? station.Service : null;
            var next = RefugeTutorial.Advance(tutorialStep, screen == ExpeditionScreen.None && input.TutorialContinuePressed, nearby);
            if (next != tutorialStep)
            {
                if (station != null && next != RefugeTutorialStep.Ready)
                {
                    visitedStation = station;
                    visitedStep = tutorialStep;
                    visitNoticeUntil = Time.unscaledTime + 3.5f;
                    feedback?.Play(UiSound.Ready);
                }
                SaveTutorialStep(next);
                if (screen == ExpeditionScreen.None)
                {
                    if (next == RefugeTutorialStep.Ready) Show(ExpeditionScreen.TutorialComplete);
                    else if (visitedStation != null) presentation?.RenderTutorialHud(visitedStep, visitedStation, visited: true);
                    else presentation?.HideTutorialHud();
                }
                return;
            }

            if (screen == ExpeditionScreen.None) presentation?.RenderTutorialHud(tutorialStep, station);
        }
    }
}
