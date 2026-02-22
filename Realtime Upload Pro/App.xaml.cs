using System.Diagnostics;
using System.Windows;
using Realtime_Upload_Pro.Services;

namespace Realtime_Upload_Pro
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            
            // Prevent app from shutting down when the verification/activation window closes
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            
            // Load saved language preference
            LoadSavedLanguage();
            
            try
            {
                var licenseService = new LicenseService();
                
                // Check if we have a local license
                if (licenseService.IsLicensed())
                {
                    // Show verification dialog while checking online
                    await VerifyLicenseWithDialog(licenseService);
                }
                else
                {
                    // No local license - show activation window
                    ShowActivationWindow();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Startup error: {ex.Message}");
                ShowActivationWindow();
            }
        }
        
        private async Task VerifyLicenseWithDialog(LicenseService licenseService)
        {
            while (true)
            {
                // Show "Verifying..." message
                var verifyingTitle = GetString("VerifyingLicenseTitle", "Verifying License");
                var verifyingMessage = GetString("VerifyingLicenseMessage", "Verifying your license...");
                
                // Show a small verification window with progress indicator
                var verifyWindow = new Window
                {
                    Title = verifyingTitle,
                    Width = 350,
                    Height = 150,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    ResizeMode = ResizeMode.NoResize,
                    Content = new System.Windows.Controls.StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Children =
                        {
                            new System.Windows.Controls.ProgressBar
                            {
                                IsIndeterminate = true,
                                Width = 250,
                                Height = 6,
                                Margin = new Thickness(0, 0, 0, 15)
                            },
                            new System.Windows.Controls.TextBlock 
                            { 
                                Text = verifyingMessage, 
                                FontSize = 14, 
                                HorizontalAlignment = HorizontalAlignment.Center 
                            }
                        }
                    }
                };
                ModernWpf.Controls.Primitives.WindowHelper.SetUseModernWindowStyle(verifyWindow, true);
                verifyWindow.Show();
                
                LicenseCheckResult result;
                try
                {
                    // Verify with server
                    result = await licenseService.CheckLicenseAsync();
                    Debug.WriteLine($"License check result: {result}");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"License check exception: {ex.Message}");
                    result = LicenseCheckResult.NetworkError;
                }
                
                verifyWindow.Close();
                
                switch (result)
                {
                    case LicenseCheckResult.Valid:
                        // Valid - show main window
                        ShowMainWindow();
                        return;
                        
                    case LicenseCheckResult.NetworkError:
                        // No internet - show retry dialog
                        SoundService.PlayError();
                        var noInternetTitle = GetString("NoInternetTitle", "No Internet");
                        var noInternetMessage = GetString("NoInternetMessage", "Cannot verify license. Check your internet connection and try again.");
                        
                        var dialogResult = MessageBox.Show(
                            noInternetMessage,
                            noInternetTitle,
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning);
                        
                        if (dialogResult == MessageBoxResult.Yes)
                        {
                            // Retry - loop continues
                            continue;
                        }
                        else
                        {
                            // Quit app
                            Shutdown();
                            return;
                        }
                        
                    case LicenseCheckResult.Locked:
                        // License is active on another device - force logout
                        SoundService.PlayError();
                        licenseService.RevokeLicense();
                        var lockedTitle = GetString("LicenseLockedTitle", "License Locked");
                        var lockedMessage = GetString("LicenseLockedMessage", "Your license is active on another device.");
                        MessageBox.Show(
                            lockedMessage,
                            lockedTitle,
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        ShowActivationWindow();
                        return;
                        
                    case LicenseCheckResult.Invalid:
                    case LicenseCheckResult.NoLicense:
                    default:
                        // Invalid license - revoke and show activation
                        SoundService.PlayError();
                        licenseService.RevokeLicense();
                        ShowActivationWindow();
                        return;
                }
            }
        }
        
        private void ShowMainWindow()
        {
            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            mainWindow.Show();
            
            try { UpdateService.Instance.Start(); } catch { }
        }
        
        private string GetString(string key, string fallback)
        {
            return TryFindResource(key) as string ?? fallback;
        }
        
        private void ShowActivationWindow()
        {
            var activationWindow = new ActivationWindow();
            MainWindow = activationWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            activationWindow.Show();
        }
        
        private void LoadSavedLanguage()
        {
            try
            {
                var savedLanguage = SettingsService.GetLanguage();
                if (savedLanguage != "id-ID") // Only change if not default
                {
                    var dict = new ResourceDictionary();
                    dict.Source = new System.Uri($"Resources/Strings.{savedLanguage}.xaml", System.UriKind.Relative);
                    
                    // Remove old localization and add new
                    for (int i = Resources.MergedDictionaries.Count - 1; i >= 0; i--)
                    {
                        var rd = Resources.MergedDictionaries[i];
                        if (rd.Source != null && rd.Source.ToString().Contains("Strings."))
                        {
                            Resources.MergedDictionaries.RemoveAt(i);
                        }
                    }
                    Resources.MergedDictionaries.Add(dict);
                }
            }
            catch { /* Use default language */ }
        }
        
        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
        }
    }
}
