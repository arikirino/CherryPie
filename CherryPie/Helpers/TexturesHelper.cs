using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Lumina.Excel;
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using CherryPie;

namespace DelvUI.Helpers
{
    public class TexturesHelper
    {
        private const int MaxIconTextureSize = 128;

        private static readonly ConcurrentDictionary<string, IDalamudTextureWrap> _downsampledWraps = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, bool> _downsampleInFlight = new(StringComparer.OrdinalIgnoreCase);
        private static volatile bool _disposed = false;

        public static IDalamudTextureWrap? GetTexture<T>(uint rowId, bool highQuality = false, uint stackCount = 0, bool hdIcon = true) where T : struct, IExcelRow<T>
        {
            var sheet = Plugin.DataManager.GetExcelSheet<T>();
            return sheet == null ? null : GetTexture<T>(sheet.GetRow(rowId), highQuality, stackCount, hdIcon);
        }

        public static IDalamudTextureWrap? GetTexture<T>(dynamic? row, bool highQuality = false, uint stackCount = 0, bool hdIcon = true) where T : struct, IExcelRow<T>
        {
            if (row == null)
            {
                return null;
            }

            var iconId = row.Icon;
            return GetTextureFromIconId(iconId, highQuality, stackCount, hdIcon);
        }

        public static ISharedImmediateTexture? GetTextureFromIconId(uint iconId, bool highQuality = false, uint stackCount = 0, bool hdIcon = true)
        {
            try
            {
                GameIconLookup gameIconLookup = new GameIconLookup(iconId, highQuality, true);
                return Plugin.TextureProvider.GetFromGameIcon(gameIconLookup);
            }
            catch
            {
                return null;
            }
        }

        public static ISharedImmediateTexture? GetTextureFromPath(string path)
        {
            try
            {
                return Plugin.TextureProvider.GetFromFile(path);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Returns an area-filtered downsampled texture wrap for large icon files (e.g. 500x500 plugin icons)
        /// so thin borders and fine details don't alias or vanish when drawn at 40-64px without mipmaps.
        /// </summary>
        public static IDalamudTextureWrap? GetDownsampledIconWrap(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;

            if (_downsampledWraps.TryGetValue(path, out IDalamudTextureWrap? cached))
            {
                return cached;
            }

            ISharedImmediateTexture? shared = GetTextureFromPath(path);
            IDalamudTextureWrap? orig = shared?.GetWrapOrDefault();
            if (orig == null) return null;

            if (orig.Width <= MaxIconTextureSize && orig.Height <= MaxIconTextureSize)
            {
                return orig;
            }

            if (!_disposed && _downsampleInFlight.TryAdd(path, true))
            {
                _ = DownsampleIconAsync(path, orig);
            }

            return orig;
        }

        private static async Task DownsampleIconAsync(string path, IDalamudTextureWrap sourceWrap)
        {
            try
            {
                var (spec, rawData) = await Plugin.TextureReadbackProvider
                    .GetRawImageAsync(sourceWrap, default, leaveWrapOpen: true)
                    .ConfigureAwait(false);

                if (_disposed) return;

                // Only handle standard 4-byte-per-pixel UNORM formats (RGBA32 / BGRA32, linear or sRGB)
                bool is4Bpp = spec.DxgiFormat is 28 or 29 or 87 or 91;
                if (!is4Bpp || spec.Width <= 0 || spec.Height <= 0 || rawData.Length < spec.Height * spec.Pitch)
                {
                    return;
                }

                float scale = MathF.Min((float)MaxIconTextureSize / spec.Width, (float)MaxIconTextureSize / spec.Height);
                int dstW = Math.Max(1, (int)MathF.Round(spec.Width * scale));
                int dstH = Math.Max(1, (int)MathF.Round(spec.Height * scale));

                byte[] dstBytes = AreaDownsample4Bpp(rawData, spec.Width, spec.Height, spec.Pitch, dstW, dstH);
                RawImageSpecification dstSpec = new RawImageSpecification(dstW, dstH, spec.DxgiFormat, dstW * 4);
                IDalamudTextureWrap newWrap = await Plugin.TextureProvider
                    .CreateFromRawAsync(dstSpec, dstBytes, $"CherryPie.Icon.{dstW}x{dstH}")
                    .ConfigureAwait(false);

                if (_disposed)
                {
                    newWrap.Dispose();
                    return;
                }

                if (_downsampledWraps.TryGetValue(path, out IDalamudTextureWrap? oldWrap))
                {
                    _downsampledWraps[path] = newWrap;
                    oldWrap.Dispose();
                }
                else
                {
                    _downsampledWraps[path] = newWrap;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.Debug($"Icon downsample skipped for {path}: {e.Message}");
            }
        }

        private static byte[] AreaDownsample4Bpp(byte[] src, int srcW, int srcH, int srcPitch, int dstW, int dstH)
        {
            byte[] dst = new byte[dstW * dstH * 4];
            float scaleX = (float)srcW / dstW;
            float scaleY = (float)srcH / dstH;

            for (int dy = 0; dy < dstH; dy++)
            {
                float sy0 = dy * scaleY;
                float sy1 = (dy + 1) * scaleY;
                int yStart = Math.Clamp((int)MathF.Floor(sy0), 0, srcH - 1);
                int yEnd = Math.Clamp((int)MathF.Ceiling(sy1) - 1, 0, srcH - 1);

                for (int dx = 0; dx < dstW; dx++)
                {
                    float sx0 = dx * scaleX;
                    float sx1 = (dx + 1) * scaleX;
                    int xStart = Math.Clamp((int)MathF.Floor(sx0), 0, srcW - 1);
                    int xEnd = Math.Clamp((int)MathF.Ceiling(sx1) - 1, 0, srcW - 1);

                    float sumC0 = 0f, sumC1 = 0f, sumC2 = 0f, sumA = 0f;
                    float totalArea = 0f, totalColorWeight = 0f;

                    for (int sy = yStart; sy <= yEnd; sy++)
                    {
                        float wy = MathF.Min(sy + 1f, sy1) - MathF.Max(sy, sy0);
                        if (wy <= 0f) continue;
                        int rowOffset = sy * srcPitch;

                        for (int sx = xStart; sx <= xEnd; sx++)
                        {
                            float wx = MathF.Min(sx + 1f, sx1) - MathF.Max(sx, sx0);
                            if (wx <= 0f) continue;

                            float area = wx * wy;
                            int idx = rowOffset + sx * 4;
                            float a = src[idx + 3] / 255f;
                            float cw = area * a;

                            sumC0 += src[idx + 0] * cw;
                            sumC1 += src[idx + 1] * cw;
                            sumC2 += src[idx + 2] * cw;
                            sumA += src[idx + 3] * area;
                            totalArea += area;
                            totalColorWeight += cw;
                        }
                    }

                    int dstIdx = (dy * dstW + dx) * 4;
                    if (totalArea > 0f)
                    {
                        dst[dstIdx + 3] = (byte)Math.Clamp((int)MathF.Round(sumA / totalArea), 0, 255);
                        if (totalColorWeight > 0.0001f)
                        {
                            dst[dstIdx + 0] = (byte)Math.Clamp((int)MathF.Round(sumC0 / totalColorWeight), 0, 255);
                            dst[dstIdx + 1] = (byte)Math.Clamp((int)MathF.Round(sumC1 / totalColorWeight), 0, 255);
                            dst[dstIdx + 2] = (byte)Math.Clamp((int)MathF.Round(sumC2 / totalColorWeight), 0, 255);
                        }
                    }
                }
            }

            return dst;
        }

        public static void Dispose()
        {
            _disposed = true;
            foreach (IDalamudTextureWrap wrap in _downsampledWraps.Values)
            {
                try { wrap.Dispose(); } catch { }
            }
            _downsampledWraps.Clear();
            _downsampleInFlight.Clear();
        }
    }
}
