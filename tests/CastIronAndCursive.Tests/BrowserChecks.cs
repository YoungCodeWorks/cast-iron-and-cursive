using System.Diagnostics;
using Xunit;

internal sealed class BrowserFactAttribute : FactAttribute
{
    public BrowserFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CAST_IRON_AND_CURSIVE_BROWSER") != "1")
            Skip = "Set CAST_IRON_AND_CURSIVE_BROWSER=1 after installing Playwright to exercise mobile browsers.";
    }
}

internal static class BrowserChecks
{
    public static async Task RunAsync(string suite, Uri origin, string? provider = null)
    {
        var start = new ProcessStartInfo("node")
        {
            WorkingDirectory = Path.GetFullPath("../../../../browser", AppContext.BaseDirectory),
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            ArgumentList = { "node_modules/@playwright/test/cli.js", "test", $"{suite}.spec.mjs",
                "--workers=3", $"--output=../../artifacts/{suite}" },
            Environment = { ["CAST_IRON_AND_CURSIVE_ORIGIN"] = origin.AbsoluteUri, ["CAST_IRON_AND_CURSIVE_PROVIDER"] = provider }
        };
        using var browser = Process.Start(start)!;
        var log = browser.StandardOutput.ReadToEndAsync();
        var errors = browser.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try
        {
            await browser.WaitForExitAsync(timeout.Token);
        }
        finally
        {
            if (!browser.HasExited) browser.Kill(entireProcessTree: true);
        }
        Assert.True(browser.ExitCode == 0, await log + await errors);
    }
}
