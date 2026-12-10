using System;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    internal sealed class SoundVariations
    {
        public AudioClip[] Clips = Array.Empty<AudioClip>();

        internal AudioClip Pick(System.Random random, ref int previous)
        {
            int count = Clips.Length;
            if (count == 0) return null;
            int next = count > 1 && previous >= 0 && previous < count ? random.Next(count - 1) : random.Next(count);
            if (count > 1 && previous >= 0 && previous < count && next >= previous) next++;
            previous = next;
            return Clips[next];
        }
    }
}
