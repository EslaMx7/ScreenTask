using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ScreenTask.Core.Capture
{
    public class WindowCaptureSource : ICaptureSource
    {
        private readonly IntPtr _hWnd;
        private readonly string _title;
        private readonly string _processName;
        private readonly Icon? _icon;
        private readonly Func<Graphics, Rectangle, Point, bool> _drawCursor;

        public IntPtr WindowHandle => _hWnd;
        public string Title => _title;
        public string ProcessName => _processName;
        public Icon? Icon => _icon;

        public WindowCaptureSource(IntPtr hWnd, string title, string processName = "", Icon? icon = null)
            : this(hWnd, title, processName, icon, CursorOverlay.DrawCursor)
        {
        }

        internal WindowCaptureSource(
            IntPtr hWnd,
            string title,
            string processName,
            Icon? icon,
            Func<Graphics, Rectangle, Point, bool> drawCursor)
        {
            ArgumentNullException.ThrowIfNull(drawCursor);

            _hWnd = hWnd;
            _title = title;
            _processName = processName;
            _icon = icon;
            _drawCursor = drawCursor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBmp, uint nFlags);

        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const uint PW_RENDERFULLCONTENT = 0x00000002;

        public string Id => $"Window_{(long)_hWnd}";

        public string DisplayName => $"App Window: {_title}";

        public Rectangle Bounds => TryGetCaptureGeometry(out Rectangle visibleBounds, out _)
            ? visibleBounds
            : Rectangle.Empty;

        public bool IsValid => IsWindow(_hWnd) && !IsIconic(_hWnd);

        public Bitmap? CaptureFrame(bool captureCursor)
        {
            if (!IsValid) return null;

            if (!TryGetCaptureGeometry(out Rectangle bounds, out Point captureOrigin))
            {
                return null;
            }

            var bmp = new Bitmap(bounds.Width, bounds.Height);
            try
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    var hdc = g.GetHdc();
                    try
                    {
                        bool printed = PrintWindow(_hWnd, hdc, PW_RENDERFULLCONTENT);
                        if (!printed)
                        {
                            // Fallback to standard PrintWindow
                            PrintWindow(_hWnd, hdc, 0);
                        }
                    }
                    finally
                    {
                        g.ReleaseHdc(hdc);
                    }

                    if (captureCursor)
                    {
                        _drawCursor(g, bounds, captureOrigin);
                    }
                }

                return bmp;
            }
            catch
            {
                bmp.Dispose();
                throw;
            }
        }

        private bool TryGetCaptureGeometry(out Rectangle visibleBounds, out Point captureOrigin)
        {
            visibleBounds = Rectangle.Empty;
            captureOrigin = Point.Empty;

            if (!IsWindow(_hWnd)) return false;

            bool hasWindowRect = GetWindowRect(_hWnd, out RECT windowRect);
            if (DwmGetWindowAttribute(_hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT frame, Marshal.SizeOf<RECT>()) == 0 &&
                frame.Width > 0 &&
                frame.Height > 0)
            {
                visibleBounds = new Rectangle(frame.Left, frame.Top, frame.Width, frame.Height);
            }
            else if (hasWindowRect && windowRect.Width > 0 && windowRect.Height > 0)
            {
                visibleBounds = new Rectangle(windowRect.Left, windowRect.Top, windowRect.Width, windowRect.Height);
            }

            if (visibleBounds.Width <= 0 || visibleBounds.Height <= 0)
            {
                return false;
            }

            captureOrigin = hasWindowRect
                ? new Point(windowRect.Left, windowRect.Top)
                : visibleBounds.Location;
            return true;
        }

        public void Dispose()
        {
        }
    }
}
