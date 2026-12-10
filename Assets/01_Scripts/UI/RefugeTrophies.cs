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
            public GameObject Exhibit, VeteranTrim;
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

            display.text = profile.SupremeGuild ? "GREMIO SUPREMO · 5/5 SELLOS" : $"SALÓN DE TROFEOS · {profile.Seals.Count}/5 SELLOS";
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                int boss = i + 1;
                var rank = HuntMasteryRules.Rank(profile, boss);
                bool master = rank == HuntRank.Master;
                bool earned = profile.Seals.Contains(CampaignRules.BossIds[i]);
                string rankName = ExpeditionHud.HuntRankName(rank);
                slot.Seal.SetActive(earned);
                slot.Plaque.SetActive(slot.Exhibit != null || rank >= HuntRank.Hunter);
                slot.Emblem.SetActive(earned && (HuntMasteryRules.Merits(profile, boss) & HuntMerit.Identity) != 0);
                slot.MasterBadge.SetActive(earned && master);
                if (slot.Exhibit != null)
                {
                    slot.RankLabel.text = $"{rankName} · {(earned ? CampaignRules.SealNames[i] : "Sin sello")}";
                    slot.Exhibit.SetActive(earned);
                    slot.VeteranTrim.SetActive(earned && rank >= HuntRank.Veteran);
                }
                else
                {
                    slot.RankLabel.text = rankName;
                    slot.Trophy.sharedMaterials = master ? masterMaterials : veteranMaterials;
                    slot.Trophy.gameObject.SetActive(rank >= HuntRank.Veteran);
                }
            }
        }
    }
}
