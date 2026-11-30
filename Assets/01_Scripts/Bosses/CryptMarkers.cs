using UnityEngine;

namespace ContractSlayers
{
    public sealed class CryptMarkers : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Renderer[] body;
        [SerializeField] private Material warningMaterial;
        [SerializeField] private GameObject echo;
        [SerializeField] private GameObject soul;
        [SerializeField] private GameObject[] hands;
        [SerializeField] private GameObject debris;
        private static readonly Color Arrival = new Color(.22f, .92f, .88f);
        private static readonly Color Danger = new Color(1f, .52f, .24f);
        private static readonly Color Ritual = new Color(.82f, .48f, 1f);
        private static readonly Color Weakness = new Color(.52f, 1f, .47f);
        private const int Segments = 20;
        private readonly Marker[] slots = new Marker[CryptCombat.HazardCapacity];
        private LineRenderer main;
        private GameObject fragments;
        private MaterialPropertyBlock properties;

        private struct Marker
        {
            public LineRenderer Warning;
            public Transform Echo;
            public Transform Soul;
            public Transform Hand;
        }

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
            main = NewLine("Crypt warning");
            fragments = Make(debris);
            for (int i = 0; i < slots.Length; i++)
                slots[i] = new Marker
                {
                    Warning = NewLine("Crypt hazard " + (i + 1)), Echo = Make(echo).transform,
                    Soul = Make(soul).transform, Hand = Make(hands[i]).transform
                };
        }

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid)
            {
                Hide();
                return;
            }
            foreach (var mesh in body) mesh.forceRenderingOff = boss.CryptVanished;
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            int tick = Mathf.FloorToInt(clock / boss.Runner.DeltaTime);
            if (boss.CryptDebrisVisible) Place(fragments.transform, boss.CryptBrokenFocusPosition, Vector3.forward);
            else fragments.SetActive(false);
            DrawMain();
            for (int i = 0; i < slots.Length; i++) DrawSlot(i, tick);
        }

        private void OnDisable()
        {
            if (main != null) Hide();
        }

        private GameObject Make(GameObject prefab)
        {
            var obj = Instantiate(prefab, transform);
            obj.SetActive(false);
            return obj;
        }

        private LineRenderer NewLine(string label)
        {
            var node = new GameObject(label);
            node.transform.SetParent(transform, false);
            var line = node.AddComponent<LineRenderer>();
            line.sharedMaterial = warningMaterial;
            line.useWorldSpace = true;
            line.widthMultiplier = .065f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void Hide()
        {
            foreach (var mesh in body) mesh.forceRenderingOff = false;
            main.enabled = false;
            fragments.SetActive(false);
            foreach (var slot in slots)
            {
                slot.Warning.enabled = false;
                slot.Echo.gameObject.SetActive(false);
                slot.Soul.gameObject.SetActive(false);
                slot.Hand.gameObject.SetActive(false);
            }
        }

        private void DrawMain()
        {
            main.enabled = false;
            if (boss.VisualState is not (BossState.Preparation or BossState.Attacking))
            {
                if (boss.CryptWeakened && !boss.AttemptFinished)
                    Outline(main, transform.position, transform.forward, 1.05f, 360, Weakness);
                return;
            }
            bool winding = boss.VisualState == BossState.Preparation;
            switch (boss.Pattern)
            {
                case BossPattern.CryptStep when boss.CryptVanished:
                    Outline(main, boss.CryptDestination, boss.CryptFacing, .88f, 360, Arrival);
                    break;
                case BossPattern.CryptCircle when winding:
                    Outline(main, boss.CryptDestination, transform.forward, boss.Crypt.CircleRadius, 360, Ritual);
                    break;
                case BossPattern.CryptLegion when winding:
                    Outline(main, boss.CryptDestination, transform.forward, 2.25f, 360, Ritual);
                    break;
                case BossPattern.CryptSentence:
                    Outline(main, transform.position, transform.forward, boss.Attack.Range, boss.Attack.Arc, Danger);
                    break;
                case BossPattern.CryptWave when winding:
                    var origin = transform.position + transform.forward * boss.Attack.Range;
                    float reach = boss.Crypt.WaveSpeed * boss.Crypt.WaveLifetime;
                    Rectangle(main, origin, transform.forward, reach, boss.Crypt.Wave.Range, Arrival);
                    break;
            }
        }

        private void DrawSlot(int index, int tick)
        {
            var marker = slots[index];
            var hazard = boss.CryptHazards[index];
            marker.Warning.enabled = false;
            if (hazard.Kind == CryptHazardKind.None || tick >= hazard.EndTick)
            {
                marker.Echo.gameObject.SetActive(false);
                marker.Soul.gameObject.SetActive(false);
                marker.Hand.gameObject.SetActive(false);
                return;
            }
            bool released = tick >= hazard.ReleaseTick;
            marker.Echo.gameObject.SetActive(hazard.Kind == CryptHazardKind.Echo);
            marker.Soul.gameObject.SetActive(hazard.Kind == CryptHazardKind.Soul);
            marker.Hand.gameObject.SetActive(hazard.Kind == CryptHazardKind.Hands && released);
            switch (hazard.Kind)
            {
                case CryptHazardKind.Echo:
                    Place(marker.Echo, hazard.Position, hazard.Direction);
                    if (tick >= hazard.ReleaseTick - CombatRules.Ticks(boss.Crypt.EchoWarning, boss.Runner.DeltaTime) &&
                        tick < hazard.ReleaseTick + CombatRules.Ticks(boss.Crypt.Echo.Timing.Active, boss.Runner.DeltaTime))
                        Outline(marker.Warning, hazard.Position, hazard.Direction, boss.Crypt.Echo.Range, boss.Crypt.Echo.Arc,
                            released ? Danger : Arrival);
                    break;
                case CryptHazardKind.Hands:
                    if (released) Place(marker.Hand, hazard.Position - Vector3.up * .22f, hazard.Direction);
                    if (tick < hazard.ReleaseTick + CombatRules.Ticks(boss.Crypt.Hands.Timing.Active, boss.Runner.DeltaTime))
                        Outline(marker.Warning, hazard.Position, hazard.Direction, boss.Crypt.HandRadius, 360, released ? Danger : Ritual);
                    break;
                case CryptHazardKind.Soul:
                    Place(marker.Soul, hazard.Position + Vector3.up * .94f, hazard.Direction);
                    Outline(marker.Warning, hazard.Position, hazard.Direction, boss.Crypt.Soul.Range, 360, released ? Danger : Arrival);
                    break;
                case CryptHazardKind.Wave:
                    var start = hazard.Position - hazard.Direction * boss.Crypt.Wave.Range;
                    Rectangle(marker.Warning, start, hazard.Direction, boss.Crypt.Wave.Range * 2, boss.Crypt.Wave.Range,
                        released ? Danger : Arrival);
                    break;
            }
        }

        private static void Place(Transform visual, Vector3 position, Vector3 direction)
        {
            visual.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            if (!visual.gameObject.activeSelf) visual.gameObject.SetActive(true);
        }

        private void Outline(LineRenderer line, Vector3 center, Vector3 direction, float radius, float arc, Color color)
        {
            center += Vector3.up * .075f;
            bool sector = arc < 360;
            line.positionCount = Segments + (sector ? 3 : 1);
            int offset = sector ? 1 : 0;
            if (sector) { line.SetPosition(0, center); line.SetPosition(Segments + 2, center); }
            for (int i = 0; i <= Segments; i++)
                line.SetPosition(i + offset, center + Quaternion.Euler(0, arc * (i / (float)Segments - .5f), 0) * direction * radius);
            Enable(line, color);
        }

        private void Rectangle(LineRenderer line, Vector3 origin, Vector3 forward, float length, float width, Color color)
        {
            origin += Vector3.up * .075f;
            var side = Vector3.Cross(Vector3.up, forward) * width;
            var end = origin + forward * length;
            line.positionCount = 5;
            line.SetPosition(0, origin - side); line.SetPosition(1, origin + side);
            line.SetPosition(2, end + side); line.SetPosition(3, end - side); line.SetPosition(4, origin - side);
            Enable(line, color);
        }

        private void Enable(LineRenderer line, Color color)
        {
            line.startColor = line.endColor = color;
            properties.SetColor("_BaseColor", color);
            line.SetPropertyBlock(properties);
            line.enabled = true;
        }
    }
}
