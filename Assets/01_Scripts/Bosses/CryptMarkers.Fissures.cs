using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class CryptMarkers
    {
        private const float SentenceGroundLife = 1.05f;
        private readonly Layer[] sentenceCracks = new Layer[CryptCombat.LaneCount];
        private readonly FissureGrowth[] growth = new FissureGrowth[CryptCombat.LaneCount * 10 + 2];
        private Mesh fissureBone, fissureCrystal;
        private int growthCount;

        private sealed class FissureGrowth
        {
            internal Layer Bone, Crystal, Mark;
        }

        private void WarmFissures()
        {
            fissureBone = rig.bones.GetComponent<ParticleSystemRenderer>().mesh;
            fissureCrystal = rig.chips.GetComponent<ParticleSystemRenderer>().mesh;
            for (int i = 0; i < sentenceCracks.Length; i++) sentenceCracks[i] = NewLayer("Sentence fissure");
        }

        private void DrawSentenceGround(float age)
        {
            if (age < 0 || age >= SentenceGroundLife) return;
            float ash = 1 - Mathf.InverseLerp(.58f, SentenceGroundLife, age);
            for (int i = 0; i < sentenceCracks.Length; i++)
            {
                float length = boss.CryptLaneLength(i);
                if (length <= .05f) continue;
                var rotation = CryptCombat.LaneRotation(Facing, i);
                var halfSize = new Vector2(CryptCombat.SentenceWidth, length) * .5f;
                var center = Ground + rotation * Vector3.forward * halfSize.y;
                Paint(sentenceCracks[i], rig.fracture, center + Vector3.up * .069f, rotation,
                    new Vector3(halfSize.x, 1, halfSize.y), Surface.Fissure, Lilac, .88f * ash);
                DrawFissureLine(center, rotation, halfSize, age, SentenceGroundLife, boss.StartedTick + i * 79);
            }
        }

        private void DrawFissureLine(Vector3 center, Quaternion rotation, Vector2 halfSize, float age, float life, int seed)
        {
            if (age < 0 || age >= life) return;
            int count = Mathf.CeilToInt(halfSize.y * 2 / 2.65f);
            for (int i = 0; i < count; i++)
            {
                float along = (i + .5f) / count;
                float side = (i & 1) == 0 ? -1 : 1;
                var point = center + rotation * new Vector3(side * halfSize.x * .34f, 0, (along * 2 - 1) * halfSize.y);
                DrawFissureGrowth(point, rotation, Mathf.Min(1.1f, halfSize.x * 1.3f), age - along * .23f, life - .23f, seed + i * 37);
            }
        }

        private void DrawWaveWake(HazardView view, Quaternion rotation, float age)
        {
            const float spacing = 2.45f, life = .72f;
            float speed = boss.Crypt.WaveSpeed;
            int first = Mathf.Max(0, Mathf.CeilToInt((age - life) * speed / spacing));
            int last = Mathf.FloorToInt(age * speed / spacing);
            for (int i = first; i <= last; i++)
            {
                float emergence = i * spacing / speed;
                var point = boss.Crypt.WavePosition(view.Position, view.Direction, emergence);
                DrawFissureGrowth(point, rotation, boss.Crypt.Wave.Range * .8f, age - emergence, life, view.Release + i * 37, true);
            }
        }

        private void DrawFissureGrowth(Vector3 ground, Quaternion rotation, float scale, float age, float life, int seed, bool mark = false)
        {
            if (age < 0 || age >= life || growthCount == growth.Length) return;
            var view = growth[growthCount] ??= new FissureGrowth
            {
                Bone = NewLayer("Rising crypt bone", rig.boneSurface),
                Crystal = NewLayer("Rising crypt crystal", rig.crystalSurface)
            };
            growthCount++;

            float variation = BossTacticsRules.Roll(seed, 0, 787);
            float side = variation < .5f ? -1 : 1;
            float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .17f, age));
            float sink = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(life - .26f, life, age));
            float reveal = rise * (1 - sink);
            float height = scale * Mathf.Lerp(.72f, 1.08f, variation);
            float baseOffset = (.88f * reveal - .49f) * height;
            Place(view.Bone, fissureBone, ground + rotation * new Vector3(side * scale * .18f, baseOffset, 0),
                rotation * Quaternion.Euler(-18, variation * 180, side * 24), new Vector3(.43f * scale, height, .56f * scale));
            Place(view.Crystal, fissureCrystal, ground + rotation * new Vector3(-side * scale * .24f, baseOffset * .83f, scale * .14f),
                rotation * Quaternion.Euler(12, variation * -150, -side * 17), new Vector3(.62f * scale, height * .83f, .68f * scale));

            if (!mark) return;
            view.Mark ??= NewLayer("Wave wake fissure");
            Paint(view.Mark, rig.fracture, ground + Vector3.up * .056f, rotation,
                new Vector3(scale * .9f, 1, scale * 1.35f), Surface.Fissure, Lilac, (1 - sink) * .82f);
        }
    }
}
