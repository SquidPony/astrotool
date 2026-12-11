using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// File safety: <see cref="DeepTimeDiagnostics.WriteCoefficients"/> rewrites LongTermFit.Coefficients.cs in the
/// checkout the tests were built from. Run from a git worktree (where ".git" is a file), that must be the worktree,
/// never the main checkout above it.
/// </summary>
public class DeepTimeRepoTests
{
    [Fact]
    public void WriteCoefficients_targets_the_checkout_the_tests_run_from()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASTROTOOL_REPO"))) return; // explicitly redirected
        string repo = DeepTimeDiagnostics.FindRepo();
        string bin = Path.GetFullPath(AppContext.BaseDirectory);
        Assert.StartsWith(Path.GetFullPath(repo).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, bin, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(repo, "AstroTool.Core", "Vendor", "AstronomyEngine", "LongTermFit.Coefficients.cs")));
        // No checkout lies between the test binaries and the one found (the nearest ".git", file or folder, wins).
        for (var d = new DirectoryInfo(bin); d != null && !string.Equals(d.FullName.TrimEnd('\\', '/'), repo.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); d = d.Parent)
            Assert.False(File.Exists(Path.Combine(d.FullName, ".git")) || Directory.Exists(Path.Combine(d.FullName, ".git")), d.FullName);
    }
}
