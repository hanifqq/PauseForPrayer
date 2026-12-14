using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;

namespace WaktuSholat.App.Services;

public static class TrayIconGenerator
{
    public static Icon CreateIcon(
        bool isLightTaskbar,
        bool isSilent,
        ThemePack themePack = ThemePack.MadinahEmerald)
    {
        const int size = 32;
        const int ss = size * 4;

        using Bitmap hi = new Bitmap(ss, ss, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(hi))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.Clear(Color.Transparent);

            Color primaryInk = isLightTaskbar
                ? Color.FromArgb(255, 24, 26, 24)     // #181A18
                : Color.FromArgb(255, 242, 244, 242); // #F2F4F2
            ThemePalette palette = ThemeCatalog.GetPalette(themePack, isLightTaskbar);
            Color accentColor = ColorTranslator.FromHtml(palette.Accent);
            Color muteBadgeColor = isLightTaskbar
                ? Color.FromArgb(255, 184, 50, 39)    // #B83227
                : Color.FromArgb(255, 242, 139, 125); // #F28B7D
            Color muteSlashInk = isLightTaskbar
                ? Color.FromArgb(255, 255, 255, 255)
                : Color.FromArgb(255, 28, 33, 31);

            float s = ss;

            // Render crescent on an isolated layer so SourceCopy cutout does not erase background ring.
            using (Bitmap crescentLayer = new Bitmap(ss, ss, PixelFormat.Format32bppArgb))
            using (Graphics cg = Graphics.FromImage(crescentLayer))
            {
                cg.SmoothingMode = SmoothingMode.AntiAlias;
                cg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                cg.Clear(Color.Transparent);

                float cx = s * 0.44f;
                float cy = s * 0.50f;
                float outerR = s * 0.38f;
                using (SolidBrush inkBrush = new SolidBrush(primaryInk))
                {
                    cg.FillEllipse(inkBrush, cx - outerR, cy - outerR, outerR * 2f, outerR * 2f);
                }

                cg.CompositingMode = CompositingMode.SourceCopy;
                using (SolidBrush clearBrush = new SolidBrush(Color.Transparent))
                {
                    float cutCx = cx + s * 0.18f;
                    float cutCy = cy - s * 0.11f;
                    float cutR = s * 0.31f;
                    cg.FillEllipse(clearBrush, cutCx - cutR, cutCy - cutR, cutR * 2f, cutR * 2f);
                }

                g.DrawImage(crescentLayer, 0, 0);
            }

            // Four-point architectural star accent
            using (SolidBrush starBrush = new SolidBrush(accentColor))
            {
                float sx = s * 0.72f;
                float sy = s * 0.28f;
                float rOuter = s * 0.135f;
                float rInner = s * 0.045f;
                PointF[] pts = new PointF[8];
                for (int i = 0; i < 8; i++)
                {
                    double angle = -Math.PI / 2.0 + i * (Math.PI / 4.0);
                    float r = (i % 2 == 0) ? rOuter : rInner;
                    pts[i] = new PointF(sx + (float)(Math.Cos(angle) * r), sy + (float)(Math.Sin(angle) * r));
                }
                g.FillPolygon(starBrush, pts);
            }

            if (isSilent)
            {
                float badgeCenterX = s * 0.76f;
                float badgeCenterY = s * 0.76f;
                float badgeR = s * 0.20f;

                // Cut a clean transparent halo around the mute badge so it stays crisp over the crescent horn.
                g.CompositingMode = CompositingMode.SourceCopy;
                using (SolidBrush haloBrush = new SolidBrush(Color.Transparent))
                {
                    float haloR = badgeR + s * 0.045f;
                    g.FillEllipse(haloBrush, badgeCenterX - haloR, badgeCenterY - haloR, haloR * 2f, haloR * 2f);
                }

                g.CompositingMode = CompositingMode.SourceOver;
                using (SolidBrush badgeBrush = new SolidBrush(muteBadgeColor))
                {
                    g.FillEllipse(badgeBrush, badgeCenterX - badgeR, badgeCenterY - badgeR, badgeR * 2f, badgeR * 2f);
                }

                using Pen barPen = new Pen(muteSlashInk, s * 0.065f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                float halfBar = badgeR * 0.50f;
                g.DrawLine(
                    barPen,
                    badgeCenterX - halfBar,
                    badgeCenterY + halfBar,
                    badgeCenterX + halfBar,
                    badgeCenterY - halfBar);
            }
        }

        using Bitmap finalBmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics dg = Graphics.FromImage(finalBmp))
        {
            dg.InterpolationMode = InterpolationMode.HighQualityBicubic;
            dg.SmoothingMode = SmoothingMode.AntiAlias;
            dg.PixelOffsetMode = PixelOffsetMode.HighQuality;
            dg.CompositingQuality = CompositingQuality.HighQuality;
            dg.DrawImage(hi, new Rectangle(0, 0, size, size));
        }

        // Encode as an in-memory ICO stream so the returned Icon owns its native handle cleanly.
        using MemoryStream icoStream = EncodeSingleIconStream(finalBmp);
        return new Icon(icoStream);
    }

    private static MemoryStream EncodeSingleIconStream(Bitmap bmp)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        int xorStride = w * 4;
        int andStride = ((w + 31) / 32) * 4;
        int imageSize = 40 + xorStride * h + andStride * h;

        MemoryStream ms = new MemoryStream();
        using (BinaryWriter bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            bw.Write((short)0);
            bw.Write((short)1);
            bw.Write((short)1);

            bw.Write((byte)w);
            bw.Write((byte)h);
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((short)1);
            bw.Write((short)32);
            bw.Write(imageSize);
            bw.Write(22);

            bw.Write(40);
            bw.Write(w);
            bw.Write(h * 2);
            bw.Write((short)1);
            bw.Write((short)32);
            bw.Write(0);
            bw.Write(xorStride * h + andStride * h);
            bw.Write(0);
            bw.Write(0);
            bw.Write(0);
            bw.Write(0);

            Rectangle rect = new Rectangle(0, 0, w, h);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] raw = new byte[Math.Abs(data.Stride) * h];
                Marshal.Copy(data.Scan0, raw, 0, raw.Length);
                for (int y = h - 1; y >= 0; y--)
                {
                    bw.Write(raw, y * data.Stride, w * 4);
                }

                for (int y = h - 1; y >= 0; y--)
                {
                    byte[] maskRow = new byte[andStride];
                    int rowOffset = y * data.Stride;
                    for (int x = 0; x < w; x++)
                    {
                        if (raw[rowOffset + x * 4 + 3] == 0)
                        {
                            maskRow[x / 8] |= (byte)(1 << (7 - (x % 8)));
                        }
                    }
                    bw.Write(maskRow);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        ms.Position = 0;
        return ms;
    }
}
