using System;
using System.Drawing;
using System.Windows.Forms;
using ScreenTask.Localization;

namespace ScreenTask.Core.Capture
{
    public class ScreenCaptureSource : ICaptureSource
    {
        private readonly int _screenIndex;

        public ScreenCaptureSource(int screenIndex = 0)
        {
            _screenIndex = screenIndex;
        }

        public string Id => $"Screen_{_screenIndex}";
        public int ScreenIndex => _screenIndex;

        public bool IsPrimary
        {
            get
            {
                var screens = Screen.AllScreens;
                return _screenIndex >= 0 && _screenIndex < screens.Length && screens[_screenIndex].Primary;
            }
        }

        public string DisplayName
        {
            get
            {
                var screens = Screen.AllScreens;
                if (_screenIndex >= 0 && _screenIndex < screens.Length)
                {
                    var s = screens[_screenIndex];
                    return $"Display {_screenIndex + 1}: {s.Bounds.Width}x{s.Bounds.Height} {(s.Primary ? "(Primary)" : "")}".Trim();
                }
                return "Primary Display";
            }
        }

        public Rectangle Bounds
        {
            get
            {
                var screens = Screen.AllScreens;
                if (_screenIndex >= 0 && _screenIndex < screens.Length)
                {
                    return screens[_screenIndex].Bounds;
                }
                return Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
            }
        }

        public bool IsValid => true;

        public Bitmap? CaptureFrame(bool captureCursor)
        {
            var bounds = Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return null;

            Bitmap? bitmap = null;
            try
            {
                bitmap = new Bitmap(bounds.Width, bounds.Height);
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);

                    if (captureCursor)
                    {
                        CursorOverlay.DrawCursor(g, bounds);
                    }
                }
                return bitmap;
            }
            catch (Exception)
            {
                bitmap?.Dispose();
                // Happens when desktop session is locked (Win+L) or screen saver / UAC desktop
                return CreateSessionLockedBitmap(bounds.Width, bounds.Height);
            }
        }

        private static Bitmap CreateSessionLockedBitmap(int width, int height)
        {
            var bmp = new Bitmap(width, height);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(20, 24, 39)); // Slate dark background
                using var brush = new SolidBrush(Color.White);
                using var font = new Font("Segoe UI", 18, FontStyle.Bold);
                var text = LocalizationService.Get(StringKeys.CaptureSessionLocked);
                using var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = LocalizationService.IsRightToLeft()
                        ? StringFormatFlags.DirectionRightToLeft
                        : 0
                };
                g.DrawString(text, font, brush, new RectangleF(0, 0, width, height), format);
            }
            return bmp;
        }

        public void Dispose()
        {
            // Nothing unmanaged to dispose
        }
    }
}
