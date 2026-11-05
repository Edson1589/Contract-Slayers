using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class RefugeTrophies : MonoBehaviour
    {
        [SerializeField] private TMP_Text display;
        private PlayerProgression shown;
        private int revision = -1;

        private void Update()
        {
            var session = TrialSession.Active;
            if (session == null || !session.IsRefuge || session.Progression == null) return;
            var progression = session.Progression;
            if (shown == progression && revision == progression.Revision) return;
            shown = progression; revision = progression.Revision;
            Draw(progression.Profile);
        }

        // Each peer displays its own saved trophies, never the host's collection.
        public void Draw(PlayerProfile profile) => display.text = ExpeditionHud.TrophyDescription(profile);
    }
}
