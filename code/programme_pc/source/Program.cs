namespace StreamdeckMaison;

static class Program
{
    public static Engine Engine;

    [STAThread]
    static void Main(string[] args)
    {
        // Une seule instance : si l'appli tourne déjà, on lui demande juste d'ouvrir ses réglages.
        using var mutex = new Mutex(true, "StreamdeckMaison_Instance", out bool first);
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "StreamdeckMaison_Show");
        if (!first)
        {
            showEvent.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        bool fromStartup = args.Any(a => a.Equals("--demarrage", StringComparison.OrdinalIgnoreCase));
        var app = new TrayApp(fromStartup);

        // Petit fil qui attend le signal d'une 2e instance
        var sync = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        var t = new Thread(() =>
        {
            while (showEvent.WaitOne())
                sync.Post(_ => app.ShowSettings(), null);
        }) { IsBackground = true, Name = "show-signal" };
        t.Start();

        Application.Run(app);
    }
}
