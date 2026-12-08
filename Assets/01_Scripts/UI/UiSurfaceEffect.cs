using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiSurfaceEffect : UnityEngine.UI.MaskableGraphic
    {
        public enum Style { None, Embers, Forge, Parchment, Ink, Runes, Steel, Frost, Practice, Smoke, Triumph, Ash, Shine, Pulse, Briar, Stone, Spectral, Corruption }

        private const float Frame = 1f / 30;
        private static Texture2D glowTexture;
        private static readonly Vector2 SolidUv = Vector2.one * .5f;
        private Style style;
        private bool ambient;
        private bool sampled;
        private bool reduced;
        private float age;
        private float frameTime;
        private float duration;
        private float origin = .5f;
        private float power;

        public override Texture mainTexture
        {
            get
            {
                if (glowTexture != null) return glowTexture;
                const int size = 64;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var position = new Vector2(x + .5f, y + .5f) * (2f / size) - Vector2.one;
                        float alpha = Mathf.Clamp01(1 - position.magnitude);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * alpha * alpha));
                    }
                glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                {
                    name = "UI Glow",
                    hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                glowTexture.SetPixels32(pixels);
                glowTexture.Apply(false, true);
                return glowTexture;
            }
        }

        public static Color Accent(Style effect) => effect switch
        {
            Style.Embers or Style.Forge => new Color(1f, .54f, .25f),
            Style.Frost => new Color(.56f, .83f, .92f),
            Style.Runes => new Color(.44f, .84f, .72f),
            Style.Ash => new Color(.77f, .44f, .49f),
            Style.Smoke => UiPalette.Muted,
            Style.Steel => new Color(.66f, .76f, .84f),
            Style.Ink => UiPalette.Paper,
            Style.Triumph => new Color(1f, .79f, .38f),
            _ => UiPalette.Gold
        };

        public static UiSurfaceEffect Attach(RectTransform target, string name)
        {
            if (target.Find(name) is Transform existing && existing.TryGetComponent<UiSurfaceEffect>(out var reused)) return reused;
            var layer = new GameObject(name, typeof(RectTransform), typeof(UiSurfaceEffect));
            layer.layer = target.gameObject.layer;
            var effect = layer.GetComponent<UiSurfaceEffect>();
            var rect = effect.rectTransform;
            rect.SetParent(target, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            effect.raycastTarget = false;
            effect.enabled = false;
            return effect;
        }

        public void Play(Style effect, Color tint, bool continuous = false, float position = .5f)
        {
            style = effect;
            ambient = continuous;
            sampled = false;
            age = frameTime = 0;
            origin = Mathf.Clamp01(position);
            reduced = UiFeedback.ReducedMotion;
            duration = effect == Style.Shine ? .64f : effect == Style.Pulse ? .48f : 1.3f;
            color = tint;
            enabled = effect != Style.None;
            SetVerticesDirty();
        }

        private void LateUpdate()
        {
            if (Application.isPlaying && !sampled) Advance(Time.unscaledDeltaTime);
        }

        internal void Sample(Style effect, Color tint, float seconds)
        {
            float time = Mathf.Floor(Mathf.Max(0, seconds) / Frame) * Frame;
            bool reduce = UiFeedback.ReducedMotion;
            if (sampled && style == effect && color == tint && age == time && reduced == reduce) return;
            sampled = ambient = true;
            style = effect;
            age = time;
            duration = 1.3f;
            reduced = reduce;
            color = tint;
            enabled = effect != Style.None;
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            if (!ambient) age = duration;
            base.OnDisable();
        }

        public void Advance(float seconds)
        {
            if (!enabled) return;
            if (reduced != UiFeedback.ReducedMotion)
            {
                reduced = UiFeedback.ReducedMotion;
                SetVerticesDirty();
            }
            if (ambient && reduced) return;
            age += Mathf.Max(0, seconds);
            if (!ambient && age >= duration) { enabled = false; return; }
            frameTime += Mathf.Max(0, seconds);
            if (frameTime < Frame) return;
            frameTime %= Frame;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (style == Style.None || rect.width <= 0 || rect.height <= 0 || age >= duration && !ambient || reduced && ambient) return;
            power = ambient ? 1 : Mathf.Clamp01(1 - age / duration);
            if (style == Style.Pulse || style == Style.Shine)
            {
                DrawAccent(mesh, rect);
                return;
            }
            DrawAtmosphere(mesh, rect);
        }

        private void DrawAtmosphere(UnityEngine.UI.VertexHelper mesh, Rect rect)
        {
            float time = reduced ? 0 : age;
            if (style is Style.Briar or Style.Stone or Style.Spectral or Style.Corruption)
            {
                DrawEncounterMotes(mesh, rect, time);
                return;
            }
            bool fire = style == Style.Embers || style == Style.Forge;
            bool constellation = style == Style.Runes || style == Style.Frost;
            bool radiant = style == Style.Triumph;
            bool metal = style == Style.Steel || style == Style.Practice;
            if (style == Style.Smoke)
            {
                for (int i = 0; i < 3; i++)
                {
                    float phase = Fraction(time * .057f + i / 3f);
                    var point = Point(rect, Mathf.Lerp(.2f, .8f, phase), .045f + i * .024f);
                    SoftDisc(mesh, point, new Vector2(rect.width * .18f, rect.height * .055f), Tint(.12f * Mathf.Sin(phase * Mathf.PI)));
                }
                return;
            }
            if (radiant && rect.width <= 300)
            {
                float radius = Mathf.Min(rect.width, rect.height) * (.25f + (reduced ? 0 : .23f * (1 - power)));
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6;
                    var point = rect.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    Star(mesh, point, i % 3 == 0 ? 6 : 3, Tint(.9f));
                }
                return;
            }
            float drift = fire ? .15f : radiant ? .095f : style == Style.Ink ? -.028f : .041f;
            int count = fire ? 24 : metal ? 8 : 16;
            if (fire || radiant || style == Style.Ash)
            {
                bool main = style == Style.Embers;
                var center = Point(rect, main ? .73f : fire ? .86f : .49f, main ? .23f : fire ? .16f : .69f);
                var radius = new Vector2(rect.width * (main ? .19f : .11f), rect.height * (main ? .16f : fire ? .10f : .17f));
                float flicker = .78f + .14f * Mathf.Sin(time * 1.7f) + .08f * Mathf.Sin(time * 3.5f);
                SoftDisc(mesh, center, radius, Tint((main ? .21f : .075f) * flicker));
                if (main) SoftDisc(mesh, center + Vector2.up * radius.y * .9f, radius * 1.25f, Tint(.10f * flicker));
            }

            for (int i = 0; i < count; i++)
            {
                float seed = Fraction((i + 1) * .618034f);
                float offset = Fraction((i + 1) * .414214f);
                float phase = Fraction(offset + time * drift * (.7f + seed * .6f));
                float fade = Mathf.Sin(phase * Mathf.PI);
                float sway = Mathf.Sin(time * (.4f + offset) + i) * .016f;
                float x = fire ? Mathf.Lerp(style == Style.Embers ? .54f : .73f, .97f, seed) + sway :
                    radiant ? Mathf.Lerp(.32f, .61f, seed) + sway :
                    constellation ? (i % 2 == 0 ? .036f + .065f * seed : .90f + .06f * seed) + sway :
                    .045f + .91f * phase;
                float y = fire ? .035f + phase * (style == Style.Embers ? .82f : .57f) :
                    radiant ? .46f + .49f * phase :
                    constellation ? .085f + .84f * phase :
                    style == Style.Parchment ? (i % 2 == 0 ? .11f : .84f) + .09f * phase :
                    (i % 2 == 0 ? .075f + offset * .047f : .89f + offset * .055f) + sway;
                float size = 1.25f + offset * (fire ? 2.3f : 1.75f);
                var point = Point(rect, x, y);
                float intensity = (fire ? .78f : radiant ? .84f : .48f) * fade;
                if ((constellation || radiant || style == Style.Parchment) && i % 4 == 0)
                    Star(mesh, point, size * 2.6f, Tint(intensity));
                else if (metal)
                    Diamond(mesh, point, style == Style.Practice ? new Vector2(1.2f, size * 2.6f) :
                        new Vector2(size * 3, .85f), Tint(intensity));
                else
                {
                    if (fire) SoftDisc(mesh, point, new Vector2(size * 3, size * 4), Tint(intensity * .31f));
                    if (style == Style.Forge)
                        Diamond(mesh, point - new Vector2(1, size), new Vector2(.62f, size * 2.7f), Tint(intensity * .53f));
                    Diamond(mesh, point, new Vector2(size * .65f, size * (fire ? 1.4f : .7f)), Tint(intensity));
                }
            }
        }

        private void DrawEncounterMotes(UnityEngine.UI.VertexHelper mesh, Rect rect, float time)
        {
            for (int i = 0; i < 20; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float seed = Fraction((i + 1) * .618034f);
                float phase = Fraction((i + 1) * .414214f + time * (.12f + seed * .15f));
                float opacity = .78f * Mathf.Sin(phase * Mathf.PI);
                float sway = Mathf.Sin(time * (1.1f + seed) + i);
                var point = Point(rect, .5f + side * (.20f + seed * .27f + sway * .03f),
                    style == Style.Stone ? .86f - phase * .69f : .14f + phase * .71f);
                float size = Mathf.Lerp(4, 13, seed);
                switch (style)
                {
                    case Style.Briar:
                        Shard(mesh, point, size, i % 3 == 0 ? .11f : .43f, sway + side, Tint(opacity));
                        break;
                    case Style.Stone:
                        Shard(mesh, point, size * .8f, .68f, i + time * .85f, Tint(opacity));
                        break;
                    case Style.Spectral:
                        SoftDisc(mesh, point, new Vector2(size * 1.5f, size * 3.6f), Tint(opacity * .55f));
                        SoftDisc(mesh, point + Vector2.down * size * 1.1f, new Vector2(size * .5f, size * 1.8f), Tint(opacity * .42f));
                        break;
                    case Style.Corruption:
                        SoftDisc(mesh, point, Vector2.one * size * 2.6f, Tint(opacity * .43f));
                        Shard(mesh, point, size, .26f, i - time * .9f, Tint(opacity));
                        break;
                }
            }
        }

        private static void Shard(UnityEngine.UI.VertexHelper mesh, Vector2 center, float size, float width, float angle, Color tint)
        {
            var axis = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * size;
            var edge = new Vector2(axis.y, -axis.x) * width;
            int start = mesh.currentVertCount;
            mesh.AddVert(center + axis, tint, SolidUv);
            mesh.AddVert(center + edge + axis * .23f, tint, SolidUv);
            mesh.AddVert(center - axis * .66f, tint * new Color(.62f, .62f, .62f, 1), SolidUv);
            mesh.AddVert(center - edge - axis * .16f, tint * new Color(.72f, .72f, .72f, 1), SolidUv);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private void DrawAccent(UnityEngine.UI.VertexHelper mesh, Rect rect)
        {
            float progress = Mathf.Clamp01(age / duration);
            if (style == Style.Shine)
            {
                float x = reduced ? .5f : Mathf.SmoothStep(.12f, .88f, progress);
                foreach (float y in EdgePositions)
                {
                    var point = Point(rect, x, y);
                    SoftDisc(mesh, point, new Vector2(rect.width * .12f, 5), Tint(.74f));
                    if (!reduced) Star(mesh, point, 7 * power, Tint(.85f));
                }
                return;
            }

            var center = Point(rect, origin, .5f);
            float halfHeight = Mathf.Clamp(rect.height * .42f, 2, 29);
            SoftDisc(mesh, center, new Vector2(Mathf.Clamp(rect.width * .17f, 8, 95), halfHeight), Tint(.42f));
            if (reduced) return;
            var light = Color.Lerp(color, Color.white, .32f);
            light.a = .88f * power;
            Star(mesh, center, Mathf.Min(10, halfHeight + 2) * (1 + progress * .34f), light);
            for (int i = 0; i < 5; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float step = (2 + i * 3) * progress;
                float y = Mathf.Sin(i * 1.8f) * halfHeight * progress;
                var point = center + new Vector2(side * step, y);
                Diamond(mesh, point, new Vector2(1.25f, 2), Tint(.75f));
            }
        }

        private static readonly float[] EdgePositions = { .07f, .93f };
        private static Vector2 Point(Rect rect, float x, float y) =>
            new Vector2(rect.xMin + rect.width * x, rect.yMin + rect.height * y);
        private static float Fraction(float value) => value - Mathf.Floor(value);
        private Color Tint(float alpha) => new Color(color.r, color.g, color.b, color.a * alpha * power);

        private static void Star(UnityEngine.UI.VertexHelper mesh, Vector2 center, float size, Color tint)
        {
            Diamond(mesh, center, new Vector2(size * .26f, size), tint);
            Diamond(mesh, center, new Vector2(size * .62f, size * .19f), tint);
        }

        private static void Diamond(UnityEngine.UI.VertexHelper mesh, Vector2 center, Vector2 size, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center + Vector2.up * size.y, tint, SolidUv);
            mesh.AddVert(center + Vector2.right * size.x, tint, SolidUv);
            mesh.AddVert(center + Vector2.down * size.y, tint, SolidUv);
            mesh.AddVert(center + Vector2.left * size.x, tint, SolidUv);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private static void SoftDisc(UnityEngine.UI.VertexHelper mesh, Vector2 center, Vector2 size, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center - size, tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-size.x, size.y), tint, Vector2.up);
            mesh.AddVert(center + size, tint, Vector2.one);
            mesh.AddVert(center + new Vector2(size.x, -size.y), tint, Vector2.right);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
