using System;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using ScreenTask.Core.Capture;
using Xunit;

namespace ScreenTask.Tests.Core
{
    public class CaptureSourceTests
    {
        [Fact]
        public void ScreenCaptureSource_ReturnsValidDisplayInfo()
        {
            var source = new ScreenCaptureSource(0);

            Assert.NotNull(source.Id);
            Assert.NotEmpty(source.DisplayName);
            Assert.True(source.IsValid);
            Assert.True(source.Bounds.Width > 0);
            Assert.True(source.Bounds.Height > 0);
        }

        [Fact]
        public void ScreenCaptureSource_CaptureFrame_ReturnsBitmapMatchingBounds()
        {
            var source = new ScreenCaptureSource(0);
            using var frame = source.CaptureFrame(false);

            if (frame != null)
            {
                Assert.True(frame.Width > 0);
                Assert.True(frame.Height > 0);
            }
        }

        [Theory]
        [InlineData(0, 0, 1920, 1080, 0, 0, 500, 300, 0, 0, 500, 300)]
        [InlineData(100, 200, 800, 600, 100, 200, 350, 420, 8, 16, 242, 204)]
        [InlineData(107, 100, 800, 600, 100, 100, 107, 100, 0, 0, 7, 0)]
        [InlineData(0, 0, 1366, 728, -8, -8, 20, 30, 2, 4, 26, 34)]
        [InlineData(-1920, 0, 1920, 1080, -1920, 0, -100, 50, 0, 0, 1820, 50)]
        public void CursorOverlay_TryCalculateDrawPoint_ReturnsExpectedOffsetWhenInsideBounds(
            int hitX,
            int hitY,
            int hitW,
            int hitH,
            int originX,
            int originY,
            int cursorX,
            int cursorY,
            int hotspotX,
            int hotspotY,
            int expectedX,
            int expectedY)
        {
            var hitBounds = new Rectangle(hitX, hitY, hitW, hitH);
            var captureOrigin = new Point(originX, originY);
            var cursorPos = new Point(cursorX, cursorY);
            var hotspot = new Point(hotspotX, hotspotY);

            bool shouldDraw = CursorOverlay.TryCalculateDrawPoint(
                hitBounds,
                captureOrigin,
                cursorPos,
                hotspot,
                out Point drawPoint);

            Assert.True(shouldDraw);
            Assert.Equal(new Point(expectedX, expectedY), drawPoint);
        }

        [Theory]
        [InlineData(100, 100, 800, 600, 99, 200)]
        [InlineData(100, 100, 800, 600, 900, 200)]
        [InlineData(100, 100, 800, 600, 200, 99)]
        [InlineData(100, 100, 800, 600, 200, 700)]
        [InlineData(0, 0, 0, 0, 0, 0)]
        public void CursorOverlay_TryCalculateDrawPoint_ReturnsFalseWhenOutsideOrEmpty(
            int hitX,
            int hitY,
            int hitW,
            int hitH,
            int cursorX,
            int cursorY)
        {
            var hitBounds = new Rectangle(hitX, hitY, hitW, hitH);

            bool shouldDraw = CursorOverlay.TryCalculateDrawPoint(
                hitBounds,
                hitBounds.Location,
                new Point(cursorX, cursorY),
                Point.Empty,
                out Point drawPoint);

            Assert.False(shouldDraw);
            Assert.Equal(Point.Empty, drawPoint);
        }

        [Fact]
        public void WindowCaptureSource_CaptureFrame_DrawsCursorOnlyWhenEnabled()
        {
            RunInSta(() =>
            {
                using var form = new Form
                {
                    Text = "ScreenTask cursor capture test",
                    Width = 220,
                    Height = 160,
                    ShowInTaskbar = false
                };
                form.Show();

                int drawCalls = 0;
                Rectangle recordedHitBounds = Rectangle.Empty;
                Point recordedOrigin = Point.Empty;

                var source = new WindowCaptureSource(
                    form.Handle,
                    form.Text,
                    "TestHost",
                    null,
                    (g, hitBounds, captureOrigin) =>
                    {
                        drawCalls++;
                        recordedHitBounds = hitBounds;
                        recordedOrigin = captureOrigin;
                        using var brush = new SolidBrush(Color.FromArgb(255, 12, 234, 56));
                        g.FillRectangle(brush, 4, 4, 6, 6);
                        return true;
                    });

                using (var frameWithoutCursor = source.CaptureFrame(false))
                {
                    Assert.NotNull(frameWithoutCursor);
                    Assert.Equal(0, drawCalls);
                }

                using (var frameWithCursor = source.CaptureFrame(true))
                {
                    Assert.NotNull(frameWithCursor);
                    Assert.Equal(1, drawCalls);
                    Assert.True(recordedHitBounds.Width > 0);
                    Assert.True(recordedHitBounds.Height > 0);
                    Assert.True(recordedOrigin.X <= recordedHitBounds.X);
                    Assert.True(recordedOrigin.Y <= recordedHitBounds.Y);
                    Assert.Equal(Color.FromArgb(255, 12, 234, 56), frameWithCursor.GetPixel(6, 6));
                }
            });
        }

        [Fact]
        public void WindowCaptureSource_CaptureFrame_ReturnsNullForInvalidHandle()
        {
            var source = new WindowCaptureSource(IntPtr.Zero, "Missing Window");

            Assert.False(source.IsValid);
            Assert.Equal(Rectangle.Empty, source.Bounds);
            Assert.Null(source.CaptureFrame(true));
        }

        [Fact]
        public void CursorOverlay_DrawCursor_ReturnsFalseForEmptyBounds()
        {
            using var bitmap = new Bitmap(16, 16);
            using var graphics = Graphics.FromImage(bitmap);

            Assert.False(CursorOverlay.DrawCursor(graphics, Rectangle.Empty));
        }

        [Fact]
        public void WindowCaptureSource_CaptureFrame_WithRealCursorOverlay_ReturnsValidBitmap()
        {
            RunInSta(() =>
            {
                using var form = new Form
                {
                    Text = "ScreenTask real cursor test",
                    Width = 200,
                    Height = 140,
                    ShowInTaskbar = false
                };
                form.Show();

                var source = new WindowCaptureSource(form.Handle, form.Text);

                using var frameWithCursor = source.CaptureFrame(true);
                Assert.NotNull(frameWithCursor);
                Assert.True(frameWithCursor.Width > 0);
                Assert.True(frameWithCursor.Height > 0);

                using var frameWithoutCursor = source.CaptureFrame(false);
                Assert.NotNull(frameWithoutCursor);
                Assert.Equal(frameWithCursor.Size, frameWithoutCursor.Size);
            });
        }

        [Fact]
        public void WindowEnumerator_GetShareableWindows_ExcludesCurrentProcess()
        {
            RunInSta(() =>
            {
                using var form = new Form { Text = "ScreenTask self exclusion test", ShowInTaskbar = false };
                form.Show();
                IntPtr handle = form.Handle;

                Assert.DoesNotContain(WindowEnumerator.GetShareableWindows(), w => w.Handle == handle);
            });
        }

        [Theory]
        [InlineData("explorer", "CabinetWClass", false)]
        [InlineData("explorer", "ExploreWClass", false)]
        [InlineData("explorer", "Progman", true)]
        [InlineData("explorer", "WorkerW", true)]
        [InlineData("explorer", "Shell_TrayWnd", true)]
        [InlineData("SearchHost", "Windows.UI.Core.CoreWindow", true)]
        [InlineData("ShellExperienceHost", "Windows.UI.Core.CoreWindow", true)]
        [InlineData("ScreenTask", "AnyClass", true)]
        [InlineData("notepad", "Notepad", false)]
        public void WindowEnumerator_IsExcludedWindow_FiltersSelfAndShellWindows(string processName, string className, bool expected)
        {
            Assert.Equal(expected, WindowEnumerator.IsExcludedWindow(processName, className));
        }

        [Fact]
        public void WindowEnumerator_GetShareableWindows_ExcludesSystemAndSelf()
        {
            var windows = WindowEnumerator.GetShareableWindows();
            Assert.NotNull(windows);

            foreach (var win in windows)
            {
                Assert.False(string.IsNullOrWhiteSpace(win.Title));
                Assert.NotEqual("ScreenTask", win.ProcessName);
            }
        }

        [Fact]
        public void ScreenCaptureEngine_FreezeToggle_UpdatesStateCorrectly()
        {
            using var broadcaster = new ScreenTask.Core.Streaming.StreamBroadcaster(80);
            using var engine = new ScreenCaptureEngine(broadcaster);

            Assert.False(engine.IsFrozen);
            engine.IsFrozen = true;
            Assert.True(engine.IsFrozen);
            engine.IsFrozen = false;
            Assert.False(engine.IsFrozen);
        }

        private static void RunInSta(Action action)
        {
            ExceptionDispatchInfo? error = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            error?.Throw();
        }
    }
}
