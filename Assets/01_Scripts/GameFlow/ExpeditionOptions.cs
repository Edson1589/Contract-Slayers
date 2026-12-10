using System;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class ExpeditionOptions
    {
        private const string AudioKey = "ContractSlayers.Audio.";
        [Range(0.01f, 1)] public float HorizontalSensitivity = 0.12f;
        [Range(0.01f, 1)] public float VerticalSensitivity = 0.12f;
        public bool InvertY;
        [Range(0, 1)] public float MasterVolume = 1;
        [Range(0, 1)] public float MusicVolume = 0.5f;
        [Range(0, 1)] public float EffectsVolume = 1;
        [Range(0, 1)] public float InterfaceVolume = .75f;
        [Range(0, 1)] public float AmbienceVolume = 1;

        internal void LoadAudio()
        {
            MasterVolume = Read(nameof(MasterVolume), MasterVolume);
            MusicVolume = Read(nameof(MusicVolume), MusicVolume);
            EffectsVolume = Read(nameof(EffectsVolume), EffectsVolume);
            InterfaceVolume = Read(nameof(InterfaceVolume), InterfaceVolume);
            AmbienceVolume = Read(nameof(AmbienceVolume), AmbienceVolume);
        }

        internal void StoreAudio()
        {
            PlayerPrefs.SetFloat(AudioKey + nameof(MasterVolume), MasterVolume);
            PlayerPrefs.SetFloat(AudioKey + nameof(MusicVolume), MusicVolume);
            PlayerPrefs.SetFloat(AudioKey + nameof(EffectsVolume), EffectsVolume);
            PlayerPrefs.SetFloat(AudioKey + nameof(InterfaceVolume), InterfaceVolume);
            PlayerPrefs.SetFloat(AudioKey + nameof(AmbienceVolume), AmbienceVolume);
        }

        private static float Read(string name, float fallback) => ClampVolume(PlayerPrefs.GetFloat(AudioKey + name, fallback), fallback);
        internal static float ClampVolume(float value, float fallback) => float.IsNaN(value) ? fallback : Mathf.Clamp01(value);

        public void Apply(HunterCamera camera)
        {
            camera.Sensitivity = HorizontalSensitivity;
            camera.VerticalSensitivity = VerticalSensitivity;
            camera.InvertY = InvertY;
            AudioListener.volume = MasterVolume;
        }
    }
}
