// In-app update: hands the downloaded APK to the phone's installer (Services/AppUpdater.cs).
// Declared here and not in AndroidManifest.xml so that the Google Play build leaves it out.
#if !PLAY_STORE
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.RequestInstallPackages)]
#endif
