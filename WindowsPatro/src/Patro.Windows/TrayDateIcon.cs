using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Patro.Core;

namespace Patro.Windows;

internal static class TrayDateIcon
{
    internal static Icon Create(NepaliDate date)
    {
        using var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);
        using var accent = new SolidBrush(Color.FromArgb(180, 35, 55));
        graphics.FillRectangle(accent, 0, 0, 32, 32);
        using var font = new Font("Nirmala UI", 22, FontStyle.Bold, GraphicsUnit.Pixel);
        System.Windows.Forms.TextRenderer.DrawText(graphics, NepaliCalendar.Digits(date.Day), font,
            new Rectangle(0, 0, 32, 32), Color.White,
            System.Windows.Forms.TextFormatFlags.HorizontalCenter | System.Windows.Forms.TextFormatFlags.VerticalCenter |
            System.Windows.Forms.TextFormatFlags.SingleLine | System.Windows.Forms.TextFormatFlags.NoPadding);
        var handle = bitmap.GetHicon();
        try
        {
            using var icon = Icon.FromHandle(handle);
            return (Icon)icon.Clone();
        }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);
}
