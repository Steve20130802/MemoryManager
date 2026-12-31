using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace MemoryManager
{
    internal class NativeTrayIcon : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct LOGFONT
        {
            public int lfHeight, lfWidth, lfEscapement, lfOrientation;
            public int lfWeight;
            public byte lfItalic, lfUnderline, lfStrikeOut, lfCharSet;
            public byte lfOutPrecision, lfClipPrecision, lfQuality, lfPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string lfFaceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO { public bool fIcon; public uint xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

        private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4, NIF_INFO = 0x10;
       private const uint NIM_ADD = 0x0, NIM_MODIFY = 0x1, NIM_DELETE = 0x2;
       private const int WM_TRAYICON = 0x8001;
        private const int WM_LBUTTONUP = 0x202, WM_LBUTTONDBLCLK = 0x203, WM_RBUTTONUP = 0x205;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpdata);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontW(int h, int w, int e, int o, int weight, byte italic, byte underline, byte strike, byte charset, byte outPrec, byte clipPrec, byte quality, byte pitch, string face);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetTextColor(IntPtr hdc, int color);
        [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] private static extern uint SetTextAlign(IntPtr hdc, uint mode);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool TextOutW(IntPtr hdc, int x, int y, string lpString, int c);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
        [DllImport("gdi32.dll")]
        private static extern uint SetPixel(IntPtr hdc, int x, int y, uint color);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter;
            public int biClrUsed, biClrImportant;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; }

       public event EventHandler DoubleClick;
       public event EventHandler RightClick;
        public event EventHandler Click;

        private IntPtr _hIcon;
        private HwndSource _hwndSource;
        private bool _disposed;

        public void Add(string tooltip)
        {
            _hIcon = CreateIconHandle();
            _hwndSource = CreateMessageWindow();

            var nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwndSource.Handle,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_TRAYICON,
                hIcon = _hIcon,
                szTip = tooltip
            };
            Shell_NotifyIcon(NIM_ADD, ref nid);
        }

        private HwndSource CreateMessageWindow()
        {
            var param = new HwndSourceParameters("TrayMsgWnd")
            {
                Width = 0, Height = 0,
                WindowStyle = unchecked((int)0x80000000) // WS_POPUP = invisible
            };
            var source = new HwndSource(param);
            source.AddHook(WndProc);
            return source;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_TRAYICON)
            {
               int notifyMsg = (int)(lParam.ToInt64() & 0xFFFF);
                if (notifyMsg == WM_LBUTTONDBLCLK) DoubleClick?.Invoke(this, EventArgs.Empty);
                else if (notifyMsg == WM_LBUTTONUP) Click?.Invoke(this, EventArgs.Empty);
               else if (notifyMsg == WM_RBUTTONUP) RightClick?.Invoke(this, EventArgs.Empty);
            }
            return IntPtr.Zero;
        }

        private static IntPtr CreateIconHandle()
        {
            const int SIZE = 16;
            
            // 创建 32 位 ARGB 颜色位图
            var bi = new BITMAPINFO {
                bmiHeader = new BITMAPINFOHEADER {
                    biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = SIZE,
                    biHeight = -SIZE, // 从上到下
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };
            
            IntPtr hdc = CreateCompatibleDC(IntPtr.Zero);
            IntPtr colorBits;
            IntPtr hbmColor = CreateDIBSection(hdc, ref bi, 0, out colorBits, IntPtr.Zero, 0);
            
            if (hbmColor == IntPtr.Zero || colorBits == IntPtr.Zero)
            {
                DeleteDC(hdc);
                return IntPtr.Zero;
            }
            
            IntPtr oldBm = SelectObject(hdc, hbmColor);
            
            // 填充品牌渐变背景（indigo #4F46E5 → violet #7C3AED，圆角裁剪）
            unsafe
            {
                uint* pixels = (uint*)colorBits;
                for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                {
                    if (!InsideRoundedRect(x, y, SIZE, 4)) { pixels[y * SIZE + x] = 0x00000000; continue; }
                    float t = (x + y) / (2f * (SIZE - 1));
                    byte cr = (byte)(0xE5 + (0xED - 0xE5) * t);
                    byte cg = (byte)(0x46 + (0x3A - 0x46) * t);
                    byte cb = (byte)(0x4F + (0x7C - 0x4F) * t);
                    pixels[y * SIZE + x] = 0xFF000000u | ((uint)cb << 16) | ((uint)cg << 8) | cr;
                }
            }
            
            // 绘制白色 "M" 文字
            SetBkMode(hdc, 1); // TRANSPARENT
            SetTextColor(hdc, 0x00FFFFFF); // White in BGR
            SetTextAlign(hdc, 0x6); // TA_CENTER | TA_BASELINE
            IntPtr font = CreateFontW(12, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 5, 0, "Arial");
            IntPtr oldFont = SelectObject(hdc, font);
            TextOutW(hdc, 8, 8, "M", 1);
            
            SelectObject(hdc, oldFont);
            DeleteObject(font);
            SelectObject(hdc, oldBm);
            
            // 修复 alpha 通道：GDI 文本绘制会把 alpha 清零；圆角外像素保持全透明
            unsafe
            {
                uint* pixels = (uint*)colorBits;
                for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                {
                    int i = y * SIZE + x;
                    pixels[i] = InsideRoundedRect(x, y, SIZE, 4) ? (pixels[i] | 0xFF000000) : 0x00000000;
                }
            }
            
            // 创建单色 mask 位图 (16x16, 1-bit)
            var maskBi = new BITMAPINFO {
                bmiHeader = new BITMAPINFOHEADER {
                    biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = SIZE,
                    biHeight = -SIZE,
                    biPlanes = 1,
                    biBitCount = 1,
                    biCompression = 0
                }
            };
            
            IntPtr maskBits;
            IntPtr hbmMask = CreateDIBSection(hdc, ref maskBi, 0, out maskBits, IntPtr.Zero, 0);
            
            if (hbmMask == IntPtr.Zero)
            {
                DeleteObject(hbmColor);
                DeleteDC(hdc);
                return IntPtr.Zero;
            }
            
            // Mask：圆角内不透明(1)、圆角外透明(0)；1bpp 每行 stride=4 字节，MSB 为最左像素
            unsafe
            {
                byte* maskPixels = (byte*)maskBits;
                for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                {
                    if (InsideRoundedRect(x, y, SIZE, 4))
                        maskPixels[y * 4 + x / 8] |= (byte)(0x80 >> (x % 8));
                }
            }
            
            DeleteDC(hdc);
            
            var ii = new ICONINFO { 
                fIcon = true, 
                xHotspot = 0, 
                yHotspot = 0, 
                hbmMask = hbmMask, 
                hbmColor = hbmColor 
            };
            IntPtr icon = CreateIconIndirect(ref ii);
            
            DeleteObject(hbmColor);
            DeleteObject(hbmMask);
            
            return icon;
        }

        private static bool InsideRoundedRect(int x, int y, int size, int radius)
        {
            int c = radius - 1;
            if (x < radius && y < radius) return Dist2(x, y, c, c) <= radius * radius;
            if (x >= size - radius && y < radius) return Dist2(x, y, size - 1 - c, c) <= radius * radius;
            if (x < radius && y >= size - radius) return Dist2(x, y, c, size - 1 - c) <= radius * radius;
            if (x >= size - radius && y >= size - radius) return Dist2(x, y, size - 1 - c, size - 1 - c) <= radius * radius;
            return true;
        }

        private static int Dist2(int x1, int y1, int x2, int y2)
        {
            int dx = x1 - x2, dy = y1 - y2;
            return dx * dx + dy * dy;
        }

        public void ShowBalloon(string title, string text)
        {
            if (_hwndSource == null) return;
            var nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwndSource.Handle,
                uID = 1,
                uFlags = NIF_INFO,
                szInfoTitle = title,
                szInfo = text,
                dwInfoFlags = 1
            };
            Shell_NotifyIcon(NIM_MODIFY, ref nid);
        }

        public void Remove()
        {
            if (_hwndSource == null) return;
            var nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwndSource.Handle,
                uID = 1
            };
            Shell_NotifyIcon(NIM_DELETE, ref nid);
            _hwndSource.RemoveHook(WndProc);
            _hwndSource.Dispose();
            _hwndSource = null;
            if (_hIcon != IntPtr.Zero) { DestroyIcon(_hIcon); _hIcon = IntPtr.Zero; }
        }

        public static void GetCursorPosition(out double x, out double y)
        {
            GetCursorPos(out POINT p);
            x = p.X; y = p.Y;
        }

        public void Dispose()
        {
            if (_disposed) return;
            Remove();
            _disposed = true;
        }
    }
}
