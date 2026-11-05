using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class ConditionVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private LineRenderer[] sectors;
        [SerializeField] private TMP_Text[] labels;
        private MaterialPropertyBlock properties;

        private void LateUpdate()
        {
            bool valid = boss != null && boss.Object != null && boss.Object.IsValid;
            Draw(valid ? boss.TerrainMask : 0, valid && boss.TerrainActive);
        }

        // Local presentation only; both warning and damage use the same frozen world-space rectangles.
        public void Draw(int mask, bool active)
        {
            for (int i = 0; i < sectors.Length; i++)
            {
                bool danger = (mask & (1 << i)) != 0;
                var line = sectors[i]; var label = labels[i];
                line.enabled = label.enabled = mask != 0;
                if (mask == 0) continue;
                var center = EncounterConditionRules.SectorCenter(i);
                float half = EncounterConditionRules.SectorSize.x * .5f;
                var a = center + new Vector3(-half, .02f, -half);
                var b = center + new Vector3(-half, .02f, half);
                var c = center + new Vector3(half, .02f, half);
                var d = center + new Vector3(half, .02f, -half);
                line.positionCount = danger ? 8 : 5;
                line.SetPosition(0, a); line.SetPosition(1, b); line.SetPosition(2, c); line.SetPosition(3, d); line.SetPosition(4, a);
                if (danger) { line.SetPosition(5, c); line.SetPosition(6, b); line.SetPosition(7, d); }
                line.widthMultiplier = danger && active ? .18f : .07f;
                line.startColor = line.endColor = danger ? (active ? Color.red : Color.yellow) : Color.cyan;
                properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", line.startColor); line.SetPropertyBlock(properties);
                label.text = $"{i + 1} · " + (danger ? active ? "[X] PELIGRO" : "[!] SALIR" : "[O] SEGURO");
                label.transform.position = center + Vector3.up * .08f;
                label.transform.rotation = Quaternion.Euler(90, 0, 0);
            }
        }
    }
}
