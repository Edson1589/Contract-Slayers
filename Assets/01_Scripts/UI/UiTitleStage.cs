using UnityEngine;

namespace ContractSlayers
{
    public sealed class UiTitleStage : MonoBehaviour
    {
        [SerializeField] private Camera cinematicCamera, gameplayCamera;
        [SerializeField] private UiPreviewModel hunter;
        private Vector3 cameraPosition;
        private PlayerProfile equippedProfile;
        private bool gameplayCameraWasEnabled;

        private void Start()
        {
            var brain = TrialSession.Active?.GetComponentInChildren<Unity.Cinemachine.CinemachineBrain>(true);
            if (brain != null) gameplayCamera = brain.GetComponent<Camera>();
            cameraPosition = cinematicCamera.transform.localPosition;
            gameplayCameraWasEnabled = gameplayCamera != null && gameplayCamera.enabled;
            if (gameplayCameraWasEnabled) gameplayCamera.enabled = false;
            cinematicCamera.enabled = true;
            hunter.Pose(0);
        }

        private void LateUpdate()
        {
            var profile = TrialSession.Active?.Progression?.Profile;
            if (profile != null && profile != equippedProfile)
            {
                hunter.Equip(PrivateRoomRules.Loadout(profile));
                equippedProfile = profile;
            }
            bool still = UiFeedback.ReducedMotion;
            if (!still) hunter.Pose(Time.unscaledDeltaTime);
            float time = Time.unscaledTime;
            cinematicCamera.transform.localPosition = still ? cameraPosition :
                cameraPosition + new Vector3(Mathf.Sin(time * .23f) * .08f, Mathf.Sin(time * .17f) * .033f, 0);
        }

        private void OnDisable()
        {
            if (cinematicCamera != null)
            {
                cinematicCamera.enabled = false;
                cinematicCamera.transform.localPosition = cameraPosition;
            }
            if (gameplayCameraWasEnabled && gameplayCamera != null) gameplayCamera.enabled = true;
            if (hunter != null) hunter.ReleasePose();
        }
    }
}
