namespace ZufeiBooster;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Report(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Report(e.ExceptionObject as Exception);

        Application.Run(new MainForm());
    }

    private static void Report(Exception? ex)
    {
        if (ex is null) return;

        try
        {
            MessageBox.Show(
                ex.Message + "\n\n" + ex.GetType().Name,
                "Zufei Booster", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch { }
    }
}
