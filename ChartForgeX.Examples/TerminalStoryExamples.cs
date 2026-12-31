using ChartForgeX.Themes;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Terminal;

internal static class TerminalStoryExamples {
    public static void Write(string output, ChartRasterScale pngOutputScale) {
        var portfolio = new TerminalTable()
            .Columns("PROJECT", "STACK", "STATUS")
            .Row("ChartForgeX", ".NET", "ready")
            .Row("ImagePlayground", "PowerShell", "ready")
            .Row("OfficeIMO", ".NET", "active");

        var story = new TerminalStory()
            .Title(@"pwsh - C:\OpenSource")
            .Dialect(TerminalDialect.PowerShell)
            .WorkingDirectory(@"C:\OpenSource")
            .Theme(TerminalThemes.PowerShell())
            .WindowStyle(TerminalWindowStyle.MacOS)
            .RasterScale((int)pngOutputScale)
            .Command("Get-ActivePortfolio | Format-Table")
            .Table(portfolio)
            .Blank()
            .Command(@".\Invoke-ReleaseValidation.ps1")
            .Output("Restoring packages...", Tone.Muted)
            .Progress("Tests", 1)
            .Output("PASS  755 tests", Tone.Success)
            .Output("Ready to publish", Tone.Success);

        story.Save(Path.Combine(output, "powershell-console-story.svg"));
        story.Save(Path.Combine(output, "powershell-console-story.html"));
        story.Save(Path.Combine(output, "powershell-console-story.png"));

        var fiveLineDemo = new TerminalStory()
            .Title("dotnet run - ChartForgeX")
            .Dialect(TerminalDialect.CSharp)
            .WorkingDirectory(@"C:\Charts")
            .Theme(TerminalThemes.Default())
            .WindowStyle(TerminalWindowStyle.WindowsTerminal)
            .Width(1000)
            .Command("using ChartForgeX; using ChartForgeX.Core; using System.Linq;", 0.65)
            .Command("var chart = new Chart().Title(\"Weekly builds\");", 0.65)
            .Command("chart.XLabels(\"Mon\", \"Tue\", \"Wed\", \"Thu\", \"Fri\");", 0.65)
            .Command("chart.Line(\"Builds\", new[] { 12d, 18d, 15d, 24d, 31d }.Select((y, x) => new ChartPoint(x + 1, y)));", 1.1)
            .Command("chart.Save(\"weekly-builds.png\");", 0.65)
            .Output("Saved weekly-builds.png (1000 x 560)", Tone.Success);
        var animation = new TerminalStoryAnimationOptions()
            .FramesPerSecond(10)
            .EndHoldSeconds(1.4);
        fiveLineDemo.Save(Path.Combine(output, "chart-in-five-lines-console-story.gif"), animation);
        fiveLineDemo.Save(Path.Combine(output, "chart-in-five-lines-console-story.apng"), animation);

        var multiShell = new TerminalStory()
            .Title("PowerShell")
            .Dialect(TerminalDialect.PowerShell)
            .WorkingDirectory(@"C:\OpenSource")
            .Theme(TerminalThemes.Campbell())
            .WindowStyle(TerminalWindowStyle.WindowsTerminal)
            .Width(1100)
            .Command("Get-Module ImagePlayground")
            .Output("ImagePlayground  3.2.0", Tone.Success)
            .OpenTab("windows-powershell", "Windows PowerShell", TerminalDialect.PowerShell, @"C:\Legacy", TerminalThemes.WindowsPowerShell(), TerminalTabIcons.WindowsPowerShell)
            .Command("$PSVersionTable.PSVersion")
            .OpenTab("ubuntu", "Ubuntu", TerminalDialect.Bash, "~/src", TerminalThemes.Ubuntu(), TerminalTabIcons.Ubuntu)
            .Command("dotnet test")
            .Output("Passed! Failed: 0", Tone.Success)
            .SelectTab("main")
            .Output("All environments are ready.", Tone.Success);
        multiShell.Save(Path.Combine(output, "multi-shell-console-story.svg"));
        multiShell.Save(Path.Combine(output, "multi-shell-console-story.gif"), animation);
    }
}
