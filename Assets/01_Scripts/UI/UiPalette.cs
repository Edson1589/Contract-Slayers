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
        public static readonly Color ParchmentInk = Hex("2C2018");
        public static readonly Color Verdigris = Hex("9FC39C");
        public static readonly Color Copper = Hex("D28F65");
        public static readonly Color SteelBlue = Hex("82AFD0");
        public static readonly Color Violet = Hex("BA9ADB");
        public static readonly Color Warning = Hex("E3A49D");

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
