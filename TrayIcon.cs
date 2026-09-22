using System;
using System.Drawing;
using System.IO;

namespace MemoryManager
{
    internal static class TrayIcon
    {
        public static Icon Create()
        {
            using var bmp = new Bitmap(16, 16);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.FromArgb(31, 78, 121));

            // 画一个白色 "M" 字母作为标识
            using var font = new Font("Arial", 10, FontStyle.Bold);
            using var brush = new SolidBrush(Color.White);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("M", font, brush, new RectangleF(0, 0, 16, 16), sf);

            return Icon.FromHandle(bmp.GetHicon());
        }
    }
}
