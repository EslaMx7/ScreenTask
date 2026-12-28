namespace Broadcast;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var form = new BroadcastForm();
        if (args is ["--verify", var directory])
        {
            try
            {
                Directory.CreateDirectory(directory);
                form.Opacity = 0;
                form.ShowInTaskbar = false;
                form.Show();
                form.Verify(directory);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "Broadcast-verify-error.txt"), error.ToString());
                return 1;
            }
        }
        Application.Run(form);
        return 0;
    }
}
