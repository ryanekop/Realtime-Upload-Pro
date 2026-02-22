using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Realtime_Upload_Pro.Models;
using Realtime_Upload_Pro.Services;
using Microsoft.Win32;

namespace Realtime_Upload_Pro.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly ILicenseService _licenseService;
        private readonly FolderMonitorService _folderMonitor;
        private readonly GoogleDriveService _driveService;

        [ObservableProperty] 
        [NotifyPropertyChangedFor(nameof(IsNotLicensed))]
        private bool _isLicensed = false;

        public bool IsNotLicensed => !IsLicensed;
        [ObservableProperty] private string _licenseKey = "";
        [ObservableProperty] private string _hardwareId = "";
        [ObservableProperty] private string _statusMessage = "Ready";
        [ObservableProperty] private bool _isMonitoring = false;
        [ObservableProperty] 
        [NotifyPropertyChangedFor(nameof(IsMonitoring))]
        private string _localFolderPath = "";
        
        partial void OnLocalFolderPathChanged(string value)
        {
            // Auto-restart monitoring when folder changes
            if (IsMonitoring && !string.IsNullOrEmpty(value) && Directory.Exists(value))
            {
                RestartMonitoring();
            }
        }
        [ObservableProperty] private string _driveFolderId = "";
        
        partial void OnDriveFolderIdChanged(string value)
        {
            // Log when Drive folder changes
            if (!string.IsNullOrEmpty(value))
            {
                TryStartMonitoring();
            }
        }
        [ObservableProperty] private string _driveFolderName = "Not Selected";
        [ObservableProperty] private FileFilterType _selectedFilter = FileFilterType.JpegOnly;
        [ObservableProperty] 
        [NotifyPropertyChangedFor(nameof(IsNotAuthenticated))]
        private bool _isAuthenticated = false;
        public bool IsNotAuthenticated => !IsAuthenticated;
        [ObservableProperty] private int _selectedFilterIndex = 0;
        
        partial void OnSelectedFilterIndexChanged(int value)
        {
            // Update filter type and restart monitoring if active
            SelectedFilter = (FileFilterType)value;
            if (IsMonitoring)
            {
                RestartMonitoring();
            }
        }
        [ObservableProperty] private string _userEmail = "";

        public FileFilterType[] FilterOptions => (FileFilterType[])Enum.GetValues(typeof(FileFilterType));
        
        // Display names with emojis for ComboBox
        public string[] FilterOptionsDisplay => new[] 
        { 
            "🖼️ JPEG", 
            "📷 RAW", 
            "📁 RAW + JPEG" 
        };
        
        // Public link management
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPublicLink))]
        private string _publicLink = "";
        
        public bool HasPublicLink => !string.IsNullOrEmpty(PublicLink);

        public ObservableCollection<LogItem> Logs { get; } = new();

        public MainViewModel()
        {
            _licenseService = new LicenseService();
            _folderMonitor = new FolderMonitorService(OnFileDetected);
            _driveService = new GoogleDriveService();

            HardwareId = _licenseService.GetHardwareId();
            CheckSavedLicense();
            
            // Try to load existing Google credentials on startup
            _ = TryLoadGoogleCredentialsAsync();
        }
        
        private async Task TryLoadGoogleCredentialsAsync()
        {
            var clientId = "250099803150-ftnge22rhjnt7762lcunqktin6kapbgf.apps.googleusercontent.com"; 
            var clientSecret = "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";
            
            bool loaded = await _driveService.TryLoadExistingCredentialsAsync(clientId, clientSecret);
            if (loaded)
            {
                IsAuthenticated = true;
                UserEmail = _driveService.UserEmail ?? "";
                StatusMessage = $"{GetLocalizedString("StatusConnected", "Connected")}: {UserEmail}";
                AddLog(GetLocalizedString("LogDriveAuthenticated", "Google Drive authenticated."), "Success");
            }
        }

        private void CheckSavedLicense()
        {
            if (_licenseService.IsLicensed())
            {
                IsLicensed = true;
                AddLog(GetLocalizedString("LogLicenseVerified", "License verified successfully."), "Success");
            }
            else
            {
                AddLog(GetLocalizedString("LogLicenseUnlicensed", "Trial / Unlicensed Mode. Please enter license."), "Info");
            }
        }

        [RelayCommand]
        private async Task ValidateLicense()
        {
            if (string.IsNullOrWhiteSpace(LicenseKey)) return;

            StatusMessage = "Validating License...";
            var result = await _licenseService.ValidateLicenseAsync(LicenseKey);
            
            if (result.Success)
            {
                IsLicensed = true;
                StatusMessage = "License Activated";
                AddLog("License Activated.", "Success");
            }
            else
            {
                StatusMessage = "Invalid License";
                AddLog("Invalid License Key or Hardware Mismatch.", "Error");
                MessageBox.Show("Invalid License Key", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private async Task AuthenticateDrive()
        {
            StatusMessage = GetLocalizedString("StatusConnecting", "Connecting...");
            var clientId = "250099803150-ftnge22rhjnt7762lcunqktin6kapbgf.apps.googleusercontent.com"; 
            var clientSecret = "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";

            // Use CancellationTokenSource to allow cancelling if browser is closed
            using var cts = new CancellationTokenSource();
            
            try
            {
                bool success = await _driveService.AuthenticateAsync(clientId, clientSecret, cts.Token);
                IsAuthenticated = success;
                
                if (success)
                {
                    UserEmail = _driveService.UserEmail ?? "";
                    StatusMessage = $"{GetLocalizedString("StatusConnected", "Connected")}: {UserEmail}";
                    AddLog(GetLocalizedString("LogDriveAuthenticated", "Google Drive authenticated."), "Success");
                    TryStartMonitoring();
                }
                else
                {
                    StatusMessage = GetLocalizedString("StatusAuthFailed", "Authentication Failed");
                    AddLog(GetLocalizedString("LogDriveAuthFailed", "Failed to authenticate Google Drive."), "Error");
                }
            }
            catch (Exception ex)
            {
                // Ensure button is re-enabled on any error
                IsAuthenticated = false;
                StatusMessage = GetLocalizedString("StatusReady", "Ready");
                AddLog($"Authentication error: {ex.Message}", "Error");
            }
        }
        
        [RelayCommand]
        private async Task SignOut()
        {
            if (!IsAuthenticated) return;
            
            await _driveService.SignOutAsync();
            IsAuthenticated = false;
            UserEmail = "";
            StatusMessage = GetLocalizedString("StatusReady", "Ready");
            AddLog(GetLocalizedString("LogSignedOut", "Signed out from Google Drive."), "Info");
        }
        
        private string GetLocalizedString(string key, string fallback)
        {
            return Application.Current.TryFindResource(key) as string ?? fallback;
        }

        [RelayCommand]
        private async Task SelectDriveFolder()
        {
            if (!IsAuthenticated)
            {
                await AuthenticateDrive();
                if (!IsAuthenticated) return;
            }

            // Open folder picker dialog
            var dialog = new FolderPickerDialog();
            dialog.Owner = Application.Current.MainWindow;
            dialog.DataContext = new FolderPickerViewModel(_driveService, dialog, (folderId, folderName) =>
            {
                DriveFolderId = folderId;
                DriveFolderName = folderName;
                AddLog($"Selected Drive Folder: {DriveFolderName}", "Success");
                TryStartMonitoring();
            });
            
            dialog.ShowDialog();
        }

        [RelayCommand]
        private void SelectLocalFolder()
        {
            // Using OpenFolderDialog (or fallback to OpenFileDialog trick)
            var dialog = new OpenFolderDialog
            {
                Title = "Select Local Folder to Watch",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };
            
            if (dialog.ShowDialog() == true)
            {
                LocalFolderPath = dialog.FolderName;
                AddLog($"Local Folder set to: {LocalFolderPath}", "Success");
                TryStartMonitoring();
            }
        }

        [RelayCommand]
        private void ToggleMonitoring()
        {
            if (IsMonitoring)
            {
                _folderMonitor.StopMonitoring();
                IsMonitoring = false;
                StatusMessage = "Monitoring Stopped";
                AddLog("Stopped folder monitoring.", "Info");
            }
            else
            {
                if (string.IsNullOrEmpty(LocalFolderPath) || !Directory.Exists(LocalFolderPath))
                {
                    AddLog("Invalid Local Folder.", "Error");
                    return;
                }

                if (string.IsNullOrEmpty(DriveFolderId))
                {
                    AddLog("Google Drive folder not selected.", "Error");
                    return;
                }

                try
                {
                    _folderMonitor.StartMonitoring(LocalFolderPath, SelectedFilter);
                    IsMonitoring = true;
                    StatusMessage = "Monitoring Active...";
                    AddLog($"Started monitoring: {LocalFolderPath}", "Success");
                }
                catch (Exception ex)
                {
                    AddLog($"Error starting monitor: {ex.Message}", "Error");
                }
            }
        }

        private async void OnFileDetected(string filePath)
        {
            var fileName = Path.GetFileName(filePath);
            var fileInfo = new FileInfo(filePath);
            var fileSizeText = FormatFileSize(fileInfo.Length);
            
            // Called from background thread - show detection with file size
            Application.Current.Dispatcher.Invoke(() =>
            {
                var detectText = GetLocalizedString("LogFileDetected", "📥 Detected:");
                AddLog($"{detectText} {fileName} ({fileSizeText})", "Info");
            });

            // Upload
            try
            {
                await UploadFile(filePath, fileName, fileInfo.Length);
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var failText = GetLocalizedString("LogUploadFailed", "❌ Upload failed:");
                    AddLog($"{failText} {fileName} - {ex.Message}", "Error");
                });
            }
        }
        
        private string FormatFileSize(long bytes)
        {
            if (bytes >= 1024 * 1024)
            {
                var mbText = GetLocalizedString("FileSizeMB", "MB");
                return $"{bytes / (1024.0 * 1024.0):F2} {mbText}";
            }
            else
            {
                var kbText = GetLocalizedString("FileSizeKB", "KB");
                return $"{bytes / 1024.0:F1} {kbText}";
            }
        }

        private async Task UploadFile(string filePath, string fileName, long fileSize)
        {
            var fileSizeText = FormatFileSize(fileSize);
            
            // Show upload starting
            Application.Current.Dispatcher.Invoke(() =>
            {
                var startText = GetLocalizedString("LogUploadStarted", "⬆️ Uploading:");
                AddLog($"{startText} {fileName} ({fileSizeText})", "Info");
            });
            
            var progress = new Progress<long>(bytes => 
            {
                // Progress tracking available but not logged to avoid spam
            });

            var fileId = await _driveService.UploadFileAsync(filePath, DriveFolderId, progress);
             
            Application.Current.Dispatcher.Invoke(() =>
            {
                var completeText = GetLocalizedString("LogUploadComplete", "✅ Uploaded:");
                AddLog($"{completeText} {fileName} ({fileSizeText})", "Upload");
            });

            // Auto-generate link if needed
            // var link = await _driveService.CreatePublicLinkAsync(fileId);
        }

        [RelayCommand]
        private void ClearLogs() => Logs.Clear();

        [RelayCommand]
        private void LaunchApp(string appName)
        {
            try
            {
                // Get possible paths for the application (x64 and x86)
                var paths = GetAppPaths(appName);
                
                if (paths.Length == 0)
                {
                    ShowAppNotFoundWarning(appName);
                    return;
                }

                // Try each path until one works
                string? foundPath = null;
                foreach (var path in paths)
                {
                    if (File.Exists(path))
                    {
                        foundPath = path;
                        break;
                    }
                }

                if (foundPath == null)
                {
                    ShowAppNotFoundWarning(appName);
                    return;
                }

                Process.Start(new ProcessStartInfo(foundPath) { UseShellExecute = true });
                AddLog($"Launched {appName}", "Success");
            }
            catch (Exception ex)
            {
                ShowAppNotFoundWarning(appName);
                AddLog($"Failed to launch {appName}: {ex.Message}", "Error");
            }
        }
        
        /// <summary>
        /// Get possible paths for an application (checks both x64 and x86 locations)
        /// </summary>
        private string[] GetAppPaths(string appName)
        {
            return appName switch
            {
                "Sony" => new[]
                {
                    @"C:\Program Files\Sony\Imaging Edge Desktop\Remote.exe",
                    @"C:\Program Files (x86)\Sony\Imaging Edge Desktop\Remote.exe"
                },
                "Canon" => new[]
                {
                    @"C:\Program Files\Canon\EOS Utility\EU3\EOS Utility 3.exe",
                    @"C:\Program Files (x86)\Canon\EOS Utility\EU3\EOS Utility 3.exe"
                },
                "Nikon" => new[]
                {
                    @"C:\Program Files\Nikon\NX Tether\NikonNXTether.exe",
                    @"C:\Program Files (x86)\Nikon\NX Tether\NikonNXTether.exe"
                },
                "Fuji" => new[]
                {
                    @"C:\Program Files\FUJIFILM\X Acquire\XAcquire.exe",
                    @"C:\Program Files (x86)\FUJIFILM\X Acquire\XAcquire.exe"
                },
                "CaptureOne" => new[]
                {
                    @"C:\Program Files\Capture One\Capture One.exe",
                    @"C:\Program Files (x86)\Capture One\Capture One.exe"
                },
                "LrC" => new[]
                {
                    @"C:\Program Files\Adobe\Adobe Lightroom Classic\Lightroom.exe",
                    @"C:\Program Files (x86)\Adobe\Adobe Lightroom Classic\Lightroom.exe"
                },
                _ => Array.Empty<string>()
            };
        }
        
        private void ShowAppNotFoundWarning(string appName)
        {
            // Play system warning sound
            SystemSounds.Exclamation.Play();
            
            // Get localized strings (fallback to English)
            var title = Application.Current.TryFindResource("AppNotFoundTitle") as string ?? "Application Not Found";
            var message = Application.Current.TryFindResource("AppNotFoundMessage") as string ?? "The application could not be found on this computer.";
            
            MessageBox.Show(message, $"{appName} - {title}", MessageBoxButton.OK, MessageBoxImage.Warning);
            AddLog($"{GetLocalizedString("LogAppNotFound", "App not found:")} {appName}", "Error");
        }

        [RelayCommand]
        private void OpenLink(string url)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        
        [RelayCommand]
        private void CopyLogs()
        {
            if (Logs.Count == 0) return;
            
            var sb = new StringBuilder();
            foreach (var log in Logs)
            {
                sb.AppendLine($"[{log.FormattedTimestamp}] {log.EmojiIcon} {log.Message}");
            }
            Clipboard.SetText(sb.ToString());
            AddLog(GetLocalizedString("LogLogsCopied", "Logs copied to clipboard."), "Success");
        }
        
        [RelayCommand]
        private void ResetConfig()
        {
            // Stop monitoring if active
            if (IsMonitoring)
            {
                _folderMonitor.StopMonitoring();
                IsMonitoring = false;
            }
            
            // Reset all config to defaults
            LocalFolderPath = "";
            DriveFolderId = "";
            DriveFolderName = "Not Selected";
            SelectedFilterIndex = 0; // JPEG Only
            SelectedFilter = FileFilterType.JpegOnly;
            StatusMessage = "Ready";
            
            AddLog("Configuration reset to defaults.", "Info");
        }
        
        [RelayCommand]
        private async Task CreateLink()
        {
            if (string.IsNullOrEmpty(DriveFolderId))
            {
                var title = Application.Current.TryFindResource("CreateLinkTitle") as string ?? "Create Link";
                var message = Application.Current.TryFindResource("SelectDriveFolderFirst") as string ?? "Please select a Drive folder first.";
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            AddLog("Creating public link...", "Info");
            
            try
            {
                // 1. Make folder public
                string? driveLink = await _driveService.MakeFolderPublicAsync(DriveFolderId);
                
                if (string.IsNullOrEmpty(driveLink))
                {
                    AddLog("Failed to make folder public.", "Error");
                    return;
                }
                
                AddLog($"Folder made public: {driveLink}", "Success");
                
                // 2. Ask for custom TinyURL alias
                var inputDialog = new InputDialog("TinyURL Shortlink", "Custom alias (e.g., WeddingABC):", DriveFolderName.Replace(" ", ""));
                inputDialog.Owner = Application.Current.MainWindow;
                
                if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(inputDialog.InputValue))
                {
                    var shortLinkService = new ShortLinkService();
                    var (success, shortUrl, errorMessage) = await shortLinkService.CreateShortLinkAsync(driveLink, inputDialog.InputValue);
                    
                    if (success && !string.IsNullOrEmpty(shortUrl))
                    {
                        PublicLink = shortUrl;
                        AddLog($"Shortlink created: {PublicLink}", "Success");
                        
                        MessageBox.Show($"Link berhasil dibuat:\n{PublicLink}", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        // Use full Drive link as fallback
                        PublicLink = driveLink;
                        AddLog($"TinyURL failed: {errorMessage ?? "Unknown error"}. Using Drive link.", "Warning");
                        MessageBox.Show($"TinyURL gagal: {errorMessage}\n\nMenggunakan link Drive:\n{driveLink}", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                else
                {
                    // User cancelled, use Drive link
                    PublicLink = driveLink;
                    AddLog($"Using Drive link: {PublicLink}", "Info");
                }
            }
            catch (Exception ex)
            {
                AddLog($"Error creating link: {ex.Message}", "Error");
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        [RelayCommand]
        private void CopyLink()
        {
            if (string.IsNullOrEmpty(PublicLink)) return;
            
            Clipboard.SetText(PublicLink);
            
            var title = Application.Current.TryFindResource("LinkCopiedTitle") as string ?? "Link Copied";
            var message = Application.Current.TryFindResource("LinkCopiedMessage") as string ?? "The public link has been copied to clipboard.";
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            AddLog("Link copied to clipboard.", "Success");
        }
        
        [RelayCommand]
        private void ShowQR()
        {
            if (string.IsNullOrEmpty(PublicLink)) return;
            
            AddLog("Generating QR Code...", "Info");
            
            try
            {
                // Generate QR Code using QRCoder
                using var qrGenerator = new QRCoder.QRCodeGenerator();
                using var qrCodeData = qrGenerator.CreateQrCode(PublicLink, QRCoder.QRCodeGenerator.ECCLevel.Q);
                using var qrCode = new QRCoder.PngByteQRCode(qrCodeData);
                byte[] qrCodeBytes = qrCode.GetGraphic(10);
                
                // Convert to BitmapImage for WPF
                using var ms = new MemoryStream(qrCodeBytes);
                var bitmapImage = new System.Windows.Media.Imaging.BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = ms;
                bitmapImage.EndInit();
                bitmapImage.Freeze();
                
                // Show QR Code in a dialog window
                var qrWindow = new Window
                {
                    Title = "QR Code",
                    Width = 400,
                    Height = 480,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = Application.Current.MainWindow,
                    ResizeMode = ResizeMode.NoResize
                };
                
                var grid = new System.Windows.Controls.Grid();
                grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
                grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
                
                var image = new System.Windows.Controls.Image 
                { 
                    Source = bitmapImage, 
                    Margin = new Thickness(20),
                    Stretch = System.Windows.Media.Stretch.Uniform
                };
                System.Windows.Controls.Grid.SetRow(image, 0);
                grid.Children.Add(image);
                
                var linkText = new System.Windows.Controls.TextBox 
                { 
                    Text = PublicLink, 
                    IsReadOnly = true,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(20, 0, 20, 10),
                    FontSize = 11
                };
                System.Windows.Controls.Grid.SetRow(linkText, 1);
                grid.Children.Add(linkText);
                
                var saveButton = new System.Windows.Controls.Button 
                { 
                    Content = "💾 Save QR Code", 
                    Padding = new Thickness(20, 10, 20, 10),
                    Margin = new Thickness(20, 0, 20, 20),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                saveButton.Click += (s, e) =>
                {
                    var saveDialog = new SaveFileDialog
                    {
                        Filter = "PNG Image|*.png",
                        FileName = $"QRCode_{DriveFolderName.Replace(" ", "_")}.png"
                    };
                    if (saveDialog.ShowDialog() == true)
                    {
                        File.WriteAllBytes(saveDialog.FileName, qrCodeBytes);
                        AddLog($"QR Code saved: {saveDialog.FileName}", "Success");
                        MessageBox.Show("QR Code saved!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                };
                System.Windows.Controls.Grid.SetRow(saveButton, 2);
                grid.Children.Add(saveButton);
                
                qrWindow.Content = grid;
                qrWindow.ShowDialog();
                
                AddLog("QR Code generated.", "Success");
            }
            catch (Exception ex)
            {
                AddLog($"Error generating QR: {ex.Message}", "Error");
                MessageBox.Show($"Error generating QR Code: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AddLog(string message, string type)
        {
            // Ensure UI thread - Add to end of list (newest at bottom)
             Application.Current.Dispatcher.Invoke(() =>
             {
                Logs.Add(new LogItem { Message = message, Icon = type, Timestamp = DateTime.Now });
             });
        }
        
        /// <summary>
        /// Auto-start monitoring when all configuration is complete
        /// </summary>
        private void TryStartMonitoring()
        {
            // Check if all required config is set
            if (string.IsNullOrEmpty(LocalFolderPath) || !Directory.Exists(LocalFolderPath))
                return;
            
            if (string.IsNullOrEmpty(DriveFolderId))
                return;
            
            if (!IsAuthenticated)
                return;
            
            // Update filter from index
            SelectedFilter = (FileFilterType)SelectedFilterIndex;
            
            // All set, start monitoring if not already
            if (!IsMonitoring)
            {
                try
                {
                    _folderMonitor.StartMonitoring(LocalFolderPath, SelectedFilter);
                    IsMonitoring = true;
                    StatusMessage = "Monitoring Active...";
                    AddLog($"Auto-started monitoring: {LocalFolderPath}", "Success");
                }
                catch (Exception ex)
                {
                    AddLog($"Error starting monitor: {ex.Message}", "Error");
                }
            }
        }
        
        /// <summary>
        /// Restart monitoring with current settings (used when folder or filter changes)
        /// </summary>
        private void RestartMonitoring()
        {
            if (!IsMonitoring) return;
            
            if (string.IsNullOrEmpty(LocalFolderPath) || !Directory.Exists(LocalFolderPath))
            {
                AddLog("Cannot restart monitoring: Invalid folder.", "Error");
                return;
            }
            
            try
            {
                _folderMonitor.StopMonitoring();
                _folderMonitor.StartMonitoring(LocalFolderPath, SelectedFilter);
                AddLog($"Restarted monitoring: {LocalFolderPath} ({SelectedFilter})", "Success");
            }
            catch (Exception ex)
            {
                AddLog($"Error restarting monitor: {ex.Message}", "Error");
                IsMonitoring = false;
            }
        }
        
        [RelayCommand]
        private void CheckUpdates()
        {
            AddLog("Checking for updates...", "Info");
            
            try
            {
                UpdateService.Instance.CheckForUpdates();
                AddLog("Update check completed.", "Success");
            }
            catch (Exception ex)
            {
                AddLog($"Update check failed: {ex.Message}", "Error");
                var title = Application.Current.TryFindResource("CheckUpdatesTitle") as string ?? "Check for Updates";
                var message = Application.Current.TryFindResource("UpdateCheckError") as string ?? "Could not check for updates. Please try again later.";
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}

