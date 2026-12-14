using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SsqLottoPet
{
    /// <summary>
    /// Pre-bakes photorealistic ray-traced 3D glossy resin sphere textures (96x96 Pbgra32)
    /// for Red Balls 01..33 and Blue Balls 01..16, plus a soft 3D contact shadow sprite.
    /// Numbers are spherically projected onto the curved front cap and ALWAYS stay upright (zero self-rotation).
    /// </summary>
    public sealed class BallTextureAtlas
    {
        private const int TexSize = 96;
        private const int MaskSize = 64;

        public readonly BitmapSource[] RedBalls = new BitmapSource[34];
        public readonly BitmapSource[] BlueBalls = new BitmapSource[17];
        public readonly BitmapSource ContactShadow;

        public BallTextureAtlas()
        {
            for (int i = 1; i <= 33; i++)
            {
                RedBalls[i] = BakeSphereSprite(i.ToString("D2"), false);
            }
            for (int i = 1; i <= 16; i++)
            {
                BlueBalls[i] = BakeSphereSprite(i.ToString("D2"), true);
            }
            ContactShadow = BakeShadowSprite();
        }

        private static float[,] RasterizeDigitMask(string twoDigits)
        {
            float[,] mask = new float[MaskSize, MaskSize];
            using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(MaskSize, MaskSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.Black);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                using (System.Drawing.Font font = new System.Drawing.Font("Segoe UI", 26.0f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
                using (System.Drawing.StringFormat sf = new System.Drawing.StringFormat(System.Drawing.StringFormat.GenericTypographic))
                using (System.Drawing.Brush white = new System.Drawing.SolidBrush(System.Drawing.Color.White))
                {
                    sf.Alignment = System.Drawing.StringAlignment.Center;
                    sf.LineAlignment = System.Drawing.StringAlignment.Center;
                    g.DrawString(twoDigits, font, white, new System.Drawing.RectangleF(0, 0.5f, MaskSize, MaskSize), sf);
                }

                for (int y = 0; y < MaskSize; y++)
                {
                    for (int x = 0; x < MaskSize; x++)
                    {
                        System.Drawing.Color c = bmp.GetPixel(x, y);
                        mask[x, y] = c.R / 255.0f;
                    }
                }
            }
            return mask;
        }

        private static float SampleMaskBilinear(float[,] mask, double u, double v)
        {
            // u, v in [0, 1]
            double fx = u * (MaskSize - 1);
            double fy = v * (MaskSize - 1);
            if (fx < 0 || fx >= MaskSize - 1 || fy < 0 || fy >= MaskSize - 1) return 0.0f;
            int x0 = (int)fx;
            int y0 = (int)fy;
            double tx = fx - x0;
            double ty = fy - y0;
            double top = mask[x0, y0] * (1.0 - tx) + mask[x0 + 1, y0] * tx;
            double bot = mask[x0, y0 + 1] * (1.0 - tx) + mask[x0 + 1, y0 + 1] * tx;
            return (float)(top * (1.0 - ty) + bot * ty);
        }

        private static BitmapSource BakeSphereSprite(string text, bool isBlue)
        {
            float[,] digitMask = RasterizeDigitMask(text);
            byte[] pixels = new byte[TexSize * TexSize * 4];

            // Studio key light (top-left-front) & warm bounce light (bottom-right)
            const double L1x = -0.40, L1y = -0.50, L1z = 0.768;
            // Half-vector between L1 and View (0, 0, 1)
            double Hx = L1x, Hy = L1y, Hz = L1z + 1.0;
            double hLen = Math.Sqrt(Hx * Hx + Hy * Hy + Hz * Hz);
            Hx /= hLen; Hy /= hLen; Hz /= hLen;

            // Secondary studio rim softbox (top-right)
            const double L2x = 0.52, L2y = -0.34, L2z = 0.783;
            double H2x = L2x, H2y = L2y, H2z = L2z + 1.0;
            double h2Len = Math.Sqrt(H2x * H2x + H2y * H2y + H2z * H2z);
            H2x /= h2Len; H2y /= h2Len; H2z /= h2Len;

            // Rich realistic phenolic billiard-resin base colors
            double bodyR = isBlue ? 0.075 : 0.855;
            double bodyG = isBlue ? 0.395 : 0.082;
            double bodyB = isBlue ? 0.905 : 0.155;

            double inkR = isBlue ? 0.045 : 0.560;
            double inkG = isBlue ? 0.195 : 0.045;
            double inkB = isBlue ? 0.520 : 0.090;

            double center = TexSize * 0.5;
            double sphereR = TexSize * 0.468;

            // 2x2 supersampling for silky anti-aliased sphere edge & crisp curved digits
            double[] subOffsets = new double[] { 0.25, 0.75 };

            for (int py = 0; py < TexSize; py++)
            {
                for (int px = 0; px < TexSize; px++)
                {
                    double accR = 0.0, accG = 0.0, accB = 0.0, accA = 0.0;

                    for (int sy = 0; sy < 2; sy++)
                    {
                        double ny = (py + subOffsets[sy] - center) / sphereR;
                        for (int sx = 0; sx < 2; sx++)
                        {
                            double nx = (px + subOffsets[sx] - center) / sphereR;
                            double r2 = nx * nx + ny * ny;
                            if (r2 > 1.0) continue;

                            double nz = Math.Sqrt(1.0 - r2);
                            double r = Math.Sqrt(r2);

                            // 1. Base Albedo: Spherically inlaid white number cap (cap radius = 0.575)
                            const double capR = 0.575;
                            double capBlend = Clamp01((capR - r) * 34.0);

                            double albR = bodyR;
                            double albG = bodyG;
                            double albB = bodyB;

                            if (capBlend > 0.001)
                            {
                                // Spherical arc-length projection so the white badge & digits curve naturally in 3D!
                                double arcFactor = (r > 1e-4) ? (Math.Asin(r) / r) : 1.0;
                                double u = 0.5 + (nx * arcFactor) / (capR * 1.92);
                                double v = 0.5 + (ny * arcFactor) / (capR * 1.92);
                                float dAlpha = SampleMaskBilinear(digitMask, u, v);

                                double medR = 0.985 * (1.0 - dAlpha) + inkR * dAlpha;
                                double medG = 0.976 * (1.0 - dAlpha) + inkG * dAlpha;
                                double medB = 0.960 * (1.0 - dAlpha) + inkB * dAlpha;

                                albR = albR * (1.0 - capBlend) + medR * capBlend;
                                albG = albG * (1.0 - capBlend) + medG * capBlend;
                                albB = albB * (1.0 - capBlend) + medB * capBlend;
                            }

                            // 2. 3D Lighting: Studio key diffuse + warm floor bounce + spherical limb AO + Fresnel sheen
                            double ndotl1 = Math.Max(0.0, nx * L1x + ny * L1y + nz * L1z);
                            double bounce = Math.Max(0.0, nx * 0.15 + ny * 0.72 + nz * 0.45);
                            double limbAo = 0.48 + 0.52 * Math.Pow(nz, 0.42);
                            double diffuse = (0.26 + 0.80 * ndotl1 + 0.16 * bounce) * limbAo;

                            double colR = albR * diffuse;
                            double colG = albG * diffuse;
                            double colB = albB * diffuse;

                            // Subtle subsurface scatter warmth in midtones
                            double sss = Math.Pow(Math.Max(0.0, 1.0 - Math.Abs(ndotl1 - 0.35)), 3.0) * 0.06 * (1.0 - capBlend);
                            if (isBlue) { colG += sss * 0.6; colB += sss * 1.4; }
                            else { colR += sss * 1.4; colG += sss * 0.3; }

                            // Clear-coat glossy specular reflections (area softbox + pinpoint mirror glint + rim reflection)
                            double ndoth1 = Math.Max(0.0, nx * Hx + ny * Hy + nz * Hz);
                            double specSoft = Math.Pow(ndoth1, 24.0) * 0.28;
                            double specSharp = Math.Pow(ndoth1, 135.0) * 0.82;

                            double ndoth2 = Math.Max(0.0, nx * H2x + ny * H2y + nz * H2z);
                            double specRim2 = Math.Pow(ndoth2, 42.0) * 0.14;

                            double fresnel = Math.Pow(1.0 - nz, 3.6) * 0.16;
                            double specTotal = specSoft + specSharp + specRim2 + fresnel;

                            colR = Clamp01(colR + specTotal);
                            colG = Clamp01(colG + specTotal);
                            colB = Clamp01(colB + specTotal * (isBlue ? 1.04 : 0.98));

                            accR += colR;
                            accG += colG;
                            accB += colB;
                            accA += 1.0;
                        }
                    }

                    int idx = (py * TexSize + px) * 4;
                    if (accA > 0.0)
                    {
                        double alpha = accA * 0.25; // Premultiplied Pbgra32!
                        double invSamples = 0.25;   // (accCol / accA) * alpha == accCol * 0.25
                        pixels[idx + 0] = (byte)Math.Min(255.0, Math.Round(accB * invSamples * 255.0));
                        pixels[idx + 1] = (byte)Math.Min(255.0, Math.Round(accG * invSamples * 255.0));
                        pixels[idx + 2] = (byte)Math.Min(255.0, Math.Round(accR * invSamples * 255.0));
                        pixels[idx + 3] = (byte)Math.Min(255.0, Math.Round(alpha * 255.0));
                    }
                }
            }

            BitmapSource bmpSrc = BitmapSource.Create(
                TexSize, TexSize, 96, 96,
                PixelFormats.Pbgra32, null,
                pixels, TexSize * 4);
            bmpSrc.Freeze();
            return bmpSrc;
        }

        private static BitmapSource BakeShadowSprite()
        {
            const int S = 64;
            byte[] pixels = new byte[S * S * 4];
            double c = S * 0.5;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    double dx = (x + 0.5 - c) / c;
                    double dy = (y + 0.5 - c) / c;
                    double r = Math.Sqrt(dx * dx + dy * dy);
                    if (r < 1.0)
                    {
                        double a = Math.Pow(1.0 - r, 2.1) * 0.46;
                        int idx = (y * S + x) * 4;
                        pixels[idx + 3] = (byte)Math.Round(a * 255.0);
                    }
                }
            }
            BitmapSource src = BitmapSource.Create(S, S, 96, 96, PixelFormats.Pbgra32, null, pixels, S * 4);
            src.Freeze();
            return src;
        }

        private static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }
    }
}
