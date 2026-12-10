using System;
using UnityEngine;

namespace ContractSlayers
{
    public enum EncounterStage { None, Waiting, Introduction, Combat, Victory, Defeat, Results }

    [CreateAssetMenu(menuName = "Contract Slayers/Encounter Presentation")]
    public sealed class EncounterPresentationSettings : ScriptableObject
    {
        [Serializable]
        public sealed class Card
        {
            [Min(.25f)] public float Seconds;
            public string Title;
            public string Subtitle;
            public Sprite Emblem;
            public UiSurfaceEffect.Style Particles;
            public Color Accent = Color.white;
            [Range(0, 1)] public float Darkness;
            [Range(-100, 0)] public float Saturation;
            [Range(0, .65f)] public float Reveal;
        }

        [Serializable]
        public sealed class Introduction
        {
            public string Boss;
            public string Subtitle;
            public Sprite Emblem;
            public UiSurfaceEffect.Style Particles;
            public Color Accent;
        }

        public const float DefaultIntroSeconds = 3, DefaultVictorySeconds = 4, DefaultDefeatSeconds = 3;
        public string EntryHint = "Cruza el umbral para iniciar la cacería.";
        public string PartyEntryHint = "Cruza el umbral con tu grupo.";
        public string ReadyLabel = "preparados";
        public Card Intro = new() { Seconds = DefaultIntroSeconds, Title = "CONTRATO INICIADO", Darkness = .30f };
        public Card Refuge = new()
        {
            Seconds = 3.6f, Title = "REFUGIO DEL GREMIO", Subtitle = "Prepara tu equipo y elige tu próximo contrato.",
            Particles = UiSurfaceEffect.Style.Embers, Accent = UiPalette.Gold, Darkness = .18f
        };
        public Card Victory = new()
        {
            Seconds = DefaultVictorySeconds, Title = "CONTRATO CUMPLIDO", Particles = UiSurfaceEffect.Style.Triumph,
            Accent = new Color(1, .76f, .36f), Darkness = .24f, Reveal = .21f
        };
        public Card Defeat = new()
        {
            Seconds = DefaultDefeatSeconds, Title = "CONTRATO FALLIDO", Subtitle = "La cacería aún no ha terminado",
            Particles = UiSurfaceEffect.Style.Ash, Accent = new Color(.78f, .35f, .36f), Darkness = .54f,
            Saturation = -76, Reveal = .23f
        };
        public Card Fallen = new()
        {
            Seconds = 2.65f, Title = "HUNTER CAÍDO", Subtitle = "Tus compañeros continúan la cacería",
            Particles = UiSurfaceEffect.Style.Ash, Accent = new Color(.83f, .44f, .42f)
        };
        public Introduction[] Bosses =
        {
            new() { Boss = "Guardián de Ceniza", Subtitle = "Custodio de las llamas eternas.",
                Particles = UiSurfaceEffect.Style.Embers, Accent = new Color(1, .54f, .27f) },
            new() { Boss = "Colmillo del Brezal", Subtitle = "Depredador del bosque olvidado.",
                Particles = UiSurfaceEffect.Style.Briar, Accent = new Color(.66f, .83f, .46f) },
            new() { Boss = "Centinela del Monolito", Subtitle = "Guardián de la piedra ancestral.",
                Particles = UiSurfaceEffect.Style.Stone, Accent = new Color(.71f, .81f, .87f) },
            new() { Boss = "Verdugo de la Cripta", Subtitle = "Ejecutor de las almas condenadas.",
                Particles = UiSurfaceEffect.Style.Spectral, Accent = new Color(.47f, .90f, .84f) },
            new() { Boss = "Soberano de la Ruina", Subtitle = "Último rey del reino caído.",
                Particles = UiSurfaceEffect.Style.Corruption, Accent = new Color(.83f, .52f, .87f) }
        };
        public AnimationCurve Opacity = new(new Keyframe(0, 0), new Keyframe(.16f, 1), new Keyframe(.78f, 1), new Keyframe(1, 0));
        public AnimationCurve Scale = new(new Keyframe(0, .97f), new Keyframe(.24f, 1), new Keyframe(1, 1.015f));

        internal static EncounterStage Stage(AttemptPhase result, bool presenting) => result switch
        {
            AttemptPhase.Preparation => presenting ? EncounterStage.Introduction : EncounterStage.Waiting,
            AttemptPhase.Combat => EncounterStage.Combat,
            AttemptPhase.Victory when presenting => EncounterStage.Victory,
            AttemptPhase.Defeat when presenting => EncounterStage.Defeat,
            _ => EncounterStage.Results
        };

        internal static float Progress(int first, int last, float tick) => Mathf.Clamp01((tick - first) / Mathf.Max(1, last - first));
        internal static bool IsSequence(EncounterStage stage) => stage is EncounterStage.Introduction or EncounterStage.Victory or EncounterStage.Defeat;
    }
}
