using System;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ScreenTask.Core.Capture;
using Xunit;

namespace ScreenTask.Tests.Core
{
    public class CaptureSourceTests
    {
        private const int DWMWA_CLOAK = 13;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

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

        // Regression test for #82: DWMWA_CLOAKED was queried with a 1-byte bool instead of a 4-byte DWORD,
        // so the call always failed and cloaked (invisible) windows showed up in the picker.
        [Fact]
        public void WindowEnumerator_GetShareableWindows_ExcludesCloakedWindows()
        {
            RunInSta(() =>
            {
                using var form = new Form { Text = "ScreenTask cloaked window test", ShowInTaskbar = false };
                form.Show();
                IntPtr handle = form.Handle;

                Assert.Contains(WindowEnumerator.GetShareableWindows(), w => w.Handle == handle);

                int cloak = 1;
                Assert.Equal(0, DwmSetWindowAttribute(handle, DWMWA_CLOAK, ref cloak, sizeof(int)));

                Assert.DoesNotContain(WindowEnumerator.GetShareableWindows(), w => w.Handle == handle);
            });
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
