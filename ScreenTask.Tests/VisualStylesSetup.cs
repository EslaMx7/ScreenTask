using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace ScreenTask.Tests;

internal static class VisualStylesSetup
{
    // Program.Main enables visual styles. Without them, tests render different controls than users see.
    [ModuleInitializer]
    internal static void Enable() => Application.EnableVisualStyles();
}
