namespace LeaveManagement.Mobile;

/// <summary>
/// Writes unexpected errors to a log file and tells the user something went wrong,
/// so the app keeps running instead of closing.
/// Log: %LOCALAPPDATA%\...\LeaveManagement\crash.log (FileSystem.AppDataDirectory).
/// </summary>
public static class CrashLog
{
    private static readonly object Gate = new();

    public static string LogPath => Path.Combine(FileSystem.AppDataDirectory, "crash.log");

    /// <summary>Hook background-task errors (call once at start-up).</summary>
    public static void Initialize()
    {
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write(e.Exception);
            e.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                Write(ex);
            }
        };
    }

    /// <summary>Log the error and show a friendly message.</summary>
    public static void Report(Exception? ex)
    {
        Write(ex);
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                var page = Application.Current?.Windows.FirstOrDefault()?.Page;
                if (page is not null)
                {
                    await page.DisplayAlertAsync("Something went wrong",
                        "That action couldn't be completed. Please try again.", "OK");
                }
            }
            catch
            {
                // Never let the error handler itself crash the app.
            }
        });
    }

    private static void Write(Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
            }
            System.Diagnostics.Debug.WriteLine(ex);
        }
        catch
        {
            // Logging must never throw.
        }
    }
}
