# PROGRESS (remove when finished)

## Goal
Get AstroTool (MAUI Blazor Hybrid astronomy app) fully functional on Windows, then Android; make it as good as
reasonable (icon, polish). Owner gave broad latitude (2026-12-03).

## State at start
- Local `feat/windows-artifact-dependency-subfolders` was stale; `origin/main` (e4af894) has the WinUI startup fix
  (Platforms/Windows/App.xaml + Program.cs). Working branch: `feat/make-functional` off main.
- Core lib builds, 88 tests pass. Windows app starts and Sky view draws once.

## QA harness
- Launch offscreen (owner rule: no windows while they're at the PC) with WebView2 DevTools port:
  `$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS='--remote-debugging-port=9333'` +
  `C:\code\StudioKit\scripts\autonomy\start-offscreen.ps1 -NoWait`; drive via CDP (scripts/qa/cdp.ps1).

## Found so far
- Render paths swallow all exceptions (`catch {}`), redraws after first frame silently fail.
- Some stars plotted far from true positions (Spica/Antares/Altair high in sky at 06:43 UTC from NYC) - verify.
- Sky map: azimuth grid puts E on the right but labels say E left; cardinal labels clipped away.
- Android manifest lacks location permissions; csproj Android SDK default path is macOS-only.
- Window mode azimuth = integrated gyro (drifts, no compass).
- Settings not persisted; limiting magnitude setting unused; template pages Counter/Weather remain.
- Repo has GitHub Actions, but StudioKit standing rule says no CI - ask owner.

## Next
Add error logging, find the render failure, fix.
