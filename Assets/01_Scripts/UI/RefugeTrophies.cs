using System;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class RefugeTrophies : MonoBehaviour
    {
        [Serializable]
        private sealed class RecognitionSlot
        {
            public GameObject Seal, Plaque, Emblem, MasterBadge;
            public TMP_Text RankLabel;
            public MeshRenderer Trophy;
        }

        [SerializeField] private TMP_Text display;
        [SerializeField] private RecognitionSlot[] slots;
        [SerializeField] private Material[] veteranMaterials, masterMaterials;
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
        public void Draw(PlayerProfile profile)
        {
            if (slots == null || slots.Length == 0)
            {
                display.text = ExpeditionHud.TrophyDescription(profile);
                return;
            }

            display.text = profile.SupremeGuild ? "GREMIO SUPREMO · 5/5 SELLOS" : $"SELLOS {profile.Seals.Count}/5";
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                int boss = i + 1;
                var rank = HuntMasteryRules.Rank(profile, boss);
                bool master = rank == HuntRank.Master;
                slot.Seal.SetActive(profile.Seals.Contains(CampaignRules.BossIds[i]));
                slot.Plaque.SetActive(rank >= HuntRank.Hunter);
                slot.RankLabel.text = ExpeditionHud.HuntRankName(rank);
                slot.Emblem.SetActive((HuntMasteryRules.Merits(profile, boss) & HuntMerit.Identity) != 0);
                slot.Trophy.sharedMaterials = master ? masterMaterials : veteranMaterials;
                slot.Trophy.gameObject.SetActive(rank >= HuntRank.Veteran);
                slot.MasterBadge.SetActive(master);
            }
        }
    }
}
