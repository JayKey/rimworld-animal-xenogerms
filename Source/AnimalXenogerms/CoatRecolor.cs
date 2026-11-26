using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// Repaints an animal's body texture in a coat color, keeping the texture's own shading. A multiply tint (what
    /// vanilla and Animal Variety Coats use) can only darken, so a brown muffalo could never turn blonde or white.
    /// Here every pixel's brightness is taken relative to the texture's average: average pixels get exactly the
    /// coat color, darker ones (outlines, shadows) go toward black, lighter ones (highlights) toward white.
    /// Textures are generated once per source texture and color and cached for the session.
    /// </summary>
    public static class CoatRecolor
    {
        private static readonly AccessTools.FieldRef<Graphic_Multi, Material[]> mats = AccessTools.FieldRefAccess<Graphic_Multi, Material[]>("mats");
        private static readonly AccessTools.FieldRef<Graphic_Multi, bool> westFlipped = AccessTools.FieldRefAccess<Graphic_Multi, bool>("westFlipped");
        private static readonly AccessTools.FieldRef<Graphic_Multi, bool> eastFlipped = AccessTools.FieldRefAccess<Graphic_Multi, bool>("eastFlipped");
        private static readonly AccessTools.FieldRef<Graphic_Multi, float> extraAngle = AccessTools.FieldRefAccess<Graphic_Multi, float>("drawRotatedExtraAngleOffset");

        private static readonly Dictionary<(Graphic, Color32), Graphic> graphics = new Dictionary<(Graphic, Color32), Graphic>();
        private static readonly Dictionary<(Texture, Color32), Texture2D> textures = new Dictionary<(Texture, Color32), Texture2D>();
        // Reading a texture back from the graphics card is by far the slowest step (it stalls the frame), so each
        // source texture is read once and every further color of that species only repaints the kept pixels.
        private static readonly Dictionary<Texture, (Color32[] pixels, float mean)> sources = new Dictionary<Texture, (Color32[], float)>();
        private static bool failed;

        /// <summary>How many coats were generated this session and how long that took (each one is a short pause).</summary>
        public static int Generated { get; private set; }
        public static double GeneratedMs { get; private set; }
        public static double SlowestMs { get; private set; }
        public static double ReadMs { get; private set; }
        public static double PaintMs { get; private set; }
        public static double UploadMs { get; private set; }
        public static long Pixels { get; private set; }
        public static int SourceCount => sources.Count;
        public static long SourceBytes
        {
            get
            {
                long bytes = 0;
                foreach ((Color32[] pixels, float mean) source in sources.Values)
                {
                    bytes += source.pixels.Length * 4L;
                }
                return bytes;
            }
        }

        private static double Since(ref long mark)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double ms = (now - mark) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            mark = now;
            return ms;
        }

        /// <summary>
        /// The source graphic repainted in <paramref name="coat"/>, or null when it can't be done here.
        /// <paramref name="tint"/> is the color the result is drawn with: white unless something other than the
        /// species' own tint colors the animal (see CoatColor.DrawTint).
        /// </summary>
        public static Graphic TryGet(Graphic source, Color coat, Color tint)
        {
            if (failed || source is not Graphic_Multi multi || !UnityData.IsInMainThread)
            {
                return null;
            }
            // Quantized so per-animal brightness variation doesn't make a texture per animal.
            Color32 key = Quantize(coat);
            if (graphics.TryGetValue((source, key), out Graphic cached))
            {
                return cached;
            }
            try
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                Graphic_Multi result = Copy(multi, key, tint);
                graphics[(source, key)] = result;
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Generated++;
                GeneratedMs += ms;
                SlowestMs = Math.Max(SlowestMs, ms);
                return result;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[Animal Xenogerms] Coat recoloring failed, falling back to a plain tint: " + e);
                return null;
            }
        }

        private static Color32 Quantize(Color c)
        {
            static byte Q(float v) => (byte)(Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(v) * 63f), 0, 63) * 4);
            return new Color32(Q(c.r), Q(c.g), Q(c.b), 255);
        }

        private static Graphic_Multi Copy(Graphic_Multi source, Color32 coat, Color tint)
        {
            Graphic_Multi copy = new Graphic_Multi
            {
                data = source.data,
                path = source.path,
                maskPath = source.maskPath,
                color = tint,
                colorTwo = source.colorTwo,
                drawSize = source.drawSize,
            };
            Material[] sourceMats = mats(source);
            Material[] copyMats = mats(copy);
            for (int i = 0; i < sourceMats.Length; i++)
            {
                Material mat = new Material(sourceMats[i]);
                if (mat.mainTexture != null)
                {
                    mat.mainTexture = Repaint(mat.mainTexture, coat);
                }
                // Many species have a gray texture tinted by the species' color (bears, cats, dogs). The coat color
                // takes the place of that tint; left on, a white coat on a grizzly would still come out brown.
                mat.color = tint;
                copyMats[i] = mat;
            }
            westFlipped(copy) = westFlipped(source);
            eastFlipped(copy) = eastFlipped(source);
            extraAngle(copy) = extraAngle(source);
            return copy;
        }

        private static Texture2D Repaint(Texture source, Color32 coat)
        {
            if (textures.TryGetValue((source, coat), out Texture2D cached))
            {
                return cached;
            }
            long mark = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!sources.TryGetValue(source, out (Color32[] pixels, float mean) read))
            {
                Color32[] original = ReadPixels(source);
                // Average brightness of the opaque part, so the body's typical shade maps to the coat color.
                double sum = 0;
                int count = 0;
                for (int i = 0; i < original.Length; i++)
                {
                    if (original[i].a > 127)
                    {
                        sum += Luminance(original[i]);
                        count++;
                    }
                }
                read = (original, count > 0 ? Mathf.Max((float)(sum / count), 0.02f) : 0.5f);
                sources[source] = read;
                ReadMs += Since(ref mark);
            }
            Color target = coat;
            float mean = read.mean;
            Color32[] pixels = new Color32[read.pixels.Length];
            Pixels += pixels.Length;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = read.pixels[i];
                if (p.a == 0)
                {
                    pixels[i] = p;
                    continue;
                }
                float k = Luminance(p) / mean;
                pixels[i] = new Color32(Shade(target.r, k), Shade(target.g, k), Shade(target.b, k), p.a);
            }

            PaintMs += Since(ref mark);
            Texture2D result = new Texture2D(source.width, source.height, TextureFormat.RGBA32, mipChain: true)
            {
                name = source.name + "_AXGCoat",
                filterMode = source.filterMode,
                wrapMode = TextureWrapMode.Clamp,
            };
            result.SetPixels32(pixels);
            result.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            UploadMs += Since(ref mark);
            textures[(source, coat)] = result;
            return result;
        }

        /// <summary>k = 1 gives the coat color; below darkens toward black, above lightens toward white.</summary>
        private static byte Shade(float c, float k)
        {
            float v = k <= 1f ? c * k : c + (1f - c) * (1f - 1f / k);
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
        }

        private static float Luminance(Color32 p) => (0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b) / 255f;

        /// <summary>Average color of the opaque part of a texture.</summary>
        internal static Color AverageColor(Texture source)
        {
            Color32[] pixels = ReadPixels(source);
            double r = 0, g = 0, b = 0;
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > 127)
                {
                    r += pixels[i].r;
                    g += pixels[i].g;
                    b += pixels[i].b;
                    count++;
                }
            }
            return count == 0 ? Color.gray : new Color((float)(r / count / 255.0), (float)(g / count / 255.0), (float)(b / count / 255.0));
        }

        /// <summary>Game textures aren't CPU-readable; copy through a render texture.</summary>
        private static Color32[] ReadPixels(Texture source)
        {
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                Texture2D readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, mipChain: false);
                readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readable.Apply();
                Color32[] pixels = readable.GetPixels32();
                UnityEngine.Object.Destroy(readable);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
