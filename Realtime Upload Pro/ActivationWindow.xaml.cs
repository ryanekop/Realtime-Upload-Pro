using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using Realtime_Upload_Pro.Services;

namespace Realtime_Upload_Pro
{
    public partial class ActivationWindow : Window
    {
        private readonly ILicenseService _licenseService;
        
        public ActivationWindow()
        {
            InitializeComponent();
            _licenseService = new LicenseService();
        }
        
        private string GetLocalizedString(string key, string fallback)
        {
            return TryFindResource(key) as string ?? fallback;
        }
        
        private async void BtnActivate_Click(object sender, RoutedEventArgs e)
        {
            var licenseKey = TxtLicenseKey.Text?.Trim();
            
            if (string.IsNullOrEmpty(licenseKey))
            {
                TxtStatus.Foreground = System.Windows.Media.Brushes.Red;
                TxtStatus.Text = GetLocalizedString("SerialEmpty", "Serial code cannot be empty");
                SoundService.PlayError();
                return;
            }
            
            BtnActivate.IsEnabled = false;
            TxtStatus.Foreground = System.Windows.Media.Brushes.Gray;
            TxtStatus.Text = GetLocalizedString("LicenseValidating", "Verifying...");
            
            try
            {
                var result = await _licenseService.ValidateLicenseAsync(licenseKey);
                
                if (result.Success)
                {
                    TxtStatus.Foreground = System.Windows.Media.Brushes.Green;
                    TxtStatus.Text = GetLocalizedString("LicenseActivated", "Activated!");
                    SoundService.PlaySuccess();
                    
                    // Small delay for user to see success message
                    await System.Threading.Tasks.Task.Delay(500);
                    
                    // Open main window and close this
                    var mainWindow = new MainWindow();
                    Application.Current.MainWindow = mainWindow;
                    mainWindow.Show();
                    this.Close();
                }
                else
                {
                    TxtStatus.Foreground = System.Windows.Media.Brushes.Red;
                    
                    // Show appropriate localized error based on error type
                    var errorMessage = result.ErrorType switch
                    {
                        "AlreadyUsed" => GetLocalizedString("LicenseAlreadyUsed", "License already used on another device. Contact Admin."),
                        "NotFound" => GetLocalizedString("LicenseNotFound", "Serial number not found"),
                        "Network" => GetLocalizedString("ConnectionFailed", "Connection failed. Check your internet."),
                        _ => GetLocalizedString("LicenseErrorGeneric", "An error occurred. Please try again.")
                    };
                    
                    TxtStatus.Text = errorMessage;
                    SoundService.PlayError();
                    BtnActivate.IsEnabled = true;
                    
                    Debug.WriteLine($"Activation failed: {result.ErrorType} - {result.Message}");
                }
            }
            catch (Exception ex)
            {
                TxtStatus.Foreground = System.Windows.Media.Brushes.Red;
                TxtStatus.Text = GetLocalizedString("LicenseErrorGeneric", "An error occurred. Please try again.");
                SoundService.PlayError();
                Debug.WriteLine($"Activation error: {ex.Message}");
                BtnActivate.IsEnabled = true;
            }
        }
        
        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch { }
            e.Handled = true;
        }
    }
}
