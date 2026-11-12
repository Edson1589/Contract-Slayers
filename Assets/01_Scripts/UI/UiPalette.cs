using UnityEngine;

namespace ContractSlayers
{
    public static class UiPalette
    {
        public static readonly Color Ink = Hex("101216");
        public static readonly Color Steel = Hex("242A32");
        public static readonly Color Gold = Hex("C4A66A");
        public static readonly Color Paper = Hex("EFE8DA");
        public static readonly Color Muted = Hex("ADB4BD");
        public static readonly Color Blood = Hex("702F39");

        public static UnityEngine.UI.ColorBlock ButtonColors(bool primary)
        {
            var colors = UnityEngine.UI.ColorBlock.defaultColorBlock;
            colors.normalColor = primary ? Blood : Steel;
            colors.highlightedColor = primary ? Hex("984551") : Hex("3A424D");
            colors.selectedColor = primary ? Hex("984551") : Hex("3A424D");
            colors.pressedColor = Hex("514330");
            colors.disabledColor = Hex("191D23");
            colors.fadeDuration = .1f;
            return colors;
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out var color);
            return color;
        }
    }
}
