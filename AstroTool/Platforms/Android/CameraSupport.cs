using Android.Content;
using Android.Content.PM;
using Android.Hardware.Camera2;
using Android.Runtime;
using Android.Webkit;
using AndroidX.Core.Content;

namespace AstroTool;

/// <summary>
/// Camera pieces for the live sky's camera view: the main back camera's field of view (from its focal length and
/// sensor size, so the drawn sky and skyline are at the same scale as the picture), and a web-view chrome client
/// that lets the page open the camera once the app holds the Android camera permission.
/// </summary>
public static class CameraSupport
{
    /// <summary>Camera2 id and the angle (degrees) across the long side of the main back camera's image.</summary>
    public static (string Id, double LongSideFovDeg)? BackCamera()
    {
        try
        {
            var mgr = Android.App.Application.Context.GetSystemService(Context.CameraService).JavaCast<CameraManager>();
            if (mgr == null) return null;
            foreach (var id in mgr.GetCameraIdList())
            {
                var ch = mgr.GetCameraCharacteristics(id);
                var facing = ch.Get(CameraCharacteristics.LensFacing).JavaCast<Java.Lang.Integer>();
                if (facing == null || facing.IntValue() != (int)LensFacing.Back) continue;
                var size = ch.Get(CameraCharacteristics.SensorInfoPhysicalSize).JavaCast<Android.Util.SizeF>();
                var focals = ch.Get(CameraCharacteristics.LensInfoAvailableFocalLengths)?.ToArray<float>();
                if (size == null || focals == null || focals.Length == 0 || focals[0] <= 0) continue;
                // The picture comes from the active part of the pixel array.
                double width = size.Width;
                var pixels = ch.Get(CameraCharacteristics.SensorInfoPixelArraySize).JavaCast<Android.Util.Size>();
                var active = ch.Get(CameraCharacteristics.SensorInfoActiveArraySize).JavaCast<Android.Graphics.Rect>();
                if (pixels != null && active != null && pixels.Width > 0) width *= active.Width() / (double)pixels.Width;
                double fov = 2 * Math.Atan(width / 2 / focals[0]) * 180 / Math.PI;
                AppLog.Info($"Camera {id}: sensor {size.Width:F2}x{size.Height:F2} mm, f {focals[0]:F2} mm, long-side FOV {fov:F1}°");
                return fov is > 30 and < 120 ? (id, fov) : null;
            }
        }
        catch (Exception ex) { AppLog.Error("CameraSupport.BackCamera", ex); }
        return null;
    }

    /// <summary>Install the camera-granting chrome client on the Blazor web view (keeps the original's behaviour).</summary>
    public static void Attach(Android.Webkit.WebView webView)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return; // WebView.WebChromeClient getter
        var original = webView.WebChromeClient;
        if (original == null || original is CameraChromeClient) return;
        webView.SetWebChromeClient(new CameraChromeClient(original));
    }

    /// <summary>Forwards to the Blazor web view's own chrome client; grants the page's camera requests.</summary>
    private sealed class CameraChromeClient(WebChromeClient inner) : WebChromeClient
    {
        public override void OnPermissionRequest(PermissionRequest? request)
        {
            if (request == null) return;
            var wanted = request.GetResources() ?? [];
            bool cameraOnly = wanted.Length > 0 && wanted.All(r => r == PermissionRequest.ResourceVideoCapture);
            bool granted = ContextCompat.CheckSelfPermission(Android.App.Application.Context, Android.Manifest.Permission.Camera) == Permission.Granted;
            if (cameraOnly && granted) request.Grant(wanted);
            else request.Deny();
        }

        public override bool OnCreateWindow(Android.Webkit.WebView? view, bool isDialog, bool isUserGesture, Android.OS.Message? resultMsg) =>
            inner.OnCreateWindow(view, isDialog, isUserGesture, resultMsg);

        public override bool OnShowFileChooser(Android.Webkit.WebView? webView, IValueCallback? filePathCallback, FileChooserParams? fileChooserParams) =>
            inner.OnShowFileChooser(webView, filePathCallback, fileChooserParams);

        public override void OnCloseWindow(Android.Webkit.WebView? window) => inner.OnCloseWindow(window);

        public override bool OnConsoleMessage(ConsoleMessage? consoleMessage) => inner.OnConsoleMessage(consoleMessage);

        public override void OnProgressChanged(Android.Webkit.WebView? view, int newProgress) => inner.OnProgressChanged(view, newProgress);

        public override void OnReceivedTitle(Android.Webkit.WebView? view, string? title) => inner.OnReceivedTitle(view, title);

        public override void OnGeolocationPermissionsShowPrompt(string? origin, GeolocationPermissions.ICallback? callback) =>
            inner.OnGeolocationPermissionsShowPrompt(origin, callback);
    }
}
