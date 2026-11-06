using System;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class ExpeditionOptions
    {
        [Range(0.01f, 1)] public float HorizontalSensitivity = 0.12f;
        [Range(0.01f, 1)] public float VerticalSensitivity = 0.12f;
        public bool InvertY;
        [Range(0, 1)] public float MasterVolume = 1;
        [Range(0, 1)] public float MusicVolume = 0.5f;
        [Range(0, 1)] public float EffectsVolume = 1;
        [Range(0, 1)] public float InterfaceVolume = .75f;
        public void Apply(HunterCamera camera)
        {
            camera.Sensitivity = HorizontalSensitivity;
            camera.VerticalSensitivity = VerticalSensitivity;
            camera.InvertY = InvertY;
            AudioListener.volume = MasterVolume;
        }
    }
}
