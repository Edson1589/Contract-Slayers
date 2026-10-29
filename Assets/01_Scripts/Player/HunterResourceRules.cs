using UnityEngine;

namespace ContractSlayers
{
    public static class HunterResourceRules
    {
        public static bool TrySpend(ref float stamina, float cost)
        {
            if (!IsFinite(stamina) || !IsFinite(cost) || stamina < 0f || cost < 0f || stamina < cost)
                return false;
            stamina -= cost;
            return true;
        }

        public static float Regenerate(float stamina, float maximum, float rate, float deltaTime)
        {
            if (!IsFinite(stamina) || !IsFinite(maximum) || !IsFinite(rate) || !IsFinite(deltaTime) ||
                maximum <= 0f || rate < 0f || deltaTime < 0f)
                return stamina;
            return Mathf.Clamp(stamina + rate * deltaTime, 0f, maximum);
        }

        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
