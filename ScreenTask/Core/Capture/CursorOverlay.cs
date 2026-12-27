using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ScreenTask.Core.Capture
{
    internal static class CursorOverlay
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINTAPI ptScreenPos;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINTAPI
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO
        {
            public int fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DrawIconEx(
            IntPtr hdc,
            int xLeft,
            int yTop,
            IntPtr hIcon,
            int cxWidth,
            int cyHeight,
            int istepIfAniCur,
            IntPtr hbrFlickerFreeDraw,
            int diFlags);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private const int CURSOR_SHOWING = 0x0001;
        private const int DI_NORMAL = 0x0003;

        private static bool IsCursorInBounds(Rectangle hitBounds, Point cursorScreenPosition)
        {
            return hitBounds.Width > 0 && hitBounds.Height > 0 && hitBounds.Contains(cursorScreenPosition);
        }

        internal static bool TryCalculateDrawPoint(
            Rectangle hitBounds,
            Point captureOrigin,
            Point cursorScreenPosition,
            Point cursorHotspot,
            out Point drawPoint)
        {
            if (!IsCursorInBounds(hitBounds, cursorScreenPosition))
            {
                drawPoint = Point.Empty;
                return false;
            }

            drawPoint = new Point(
                cursorScreenPosition.X - captureOrigin.X - cursorHotspot.X,
                cursorScreenPosition.Y - captureOrigin.Y - cursorHotspot.Y);
            return true;
        }

        internal static bool DrawCursor(Graphics graphics, Rectangle captureBounds)
        {
            return DrawCursor(graphics, captureBounds, captureBounds.Location);
        }

        internal static bool DrawCursor(Graphics graphics, Rectangle hitBounds, Point captureOrigin)
        {
            ArgumentNullException.ThrowIfNull(graphics);

            if (hitBounds.Width <= 0 || hitBounds.Height <= 0)
            {
                return false;
            }

            try
            {
                var pci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
                if (!GetCursorInfo(ref pci) || (pci.flags & CURSOR_SHOWING) == 0 || pci.hCursor == IntPtr.Zero)
                {
                    return false;
                }

                var cursorScreenPosition = new Point(pci.ptScreenPos.x, pci.ptScreenPos.y);
                if (!IsCursorInBounds(hitBounds, cursorScreenPosition))
                {
                    return false;
                }

                Point hotspot = GetCursorHotspot(pci.hCursor);
                if (!TryCalculateDrawPoint(hitBounds, captureOrigin, cursorScreenPosition, hotspot, out Point drawPoint))
                {
                    return false;
                }

                IntPtr hdc = graphics.GetHdc();
                try
                {
                    return DrawIconEx(hdc, drawPoint.X, drawPoint.Y, pci.hCursor, 0, 0, 0, IntPtr.Zero, DI_NORMAL);
                }
                finally
                {
                    graphics.ReleaseHdc(hdc);
                }
            }
            catch (Exception)
            {
                // Ignore transient GDI or desktop-switch cursor errors during frame capture
                return false;
            }
        }

        private static Point GetCursorHotspot(IntPtr hCursor)
        {
            if (!GetIconInfo(hCursor, out ICONINFO iconInfo))
            {
                return Point.Empty;
            }

            try
            {
                return new Point(iconInfo.xHotspot, iconInfo.yHotspot);
            }
            finally
            {
                if (iconInfo.hbmMask != IntPtr.Zero)
                {
                    DeleteObject(iconInfo.hbmMask);
                }

                if (iconInfo.hbmColor != IntPtr.Zero)
                {
                    DeleteObject(iconInfo.hbmColor);
                }
            }
        }
    }
}
