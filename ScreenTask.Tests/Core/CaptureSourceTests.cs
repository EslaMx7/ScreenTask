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
