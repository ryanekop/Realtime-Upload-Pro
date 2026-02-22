using System;
using System.Diagnostics;
using System.Windows;
using AutoUpdaterDotNET;

namespace Realtime_Upload_Pro.Services
{
    public class UpdateService
    {
        private static UpdateService? _instance;
        private bool _isManualCheck = false;
        
        // Singleton instance
        public static UpdateService Instance => _instance ??= new UpdateService();
        
        // AppCast URL - AutoUpdater.NET XML format
        private const string AppCastUrl = "https://gist.githubusercontent.com/ryanekop/aa7d8cbca504f968884a9d7ae4fd5fe6/raw/realtimeuploadpro.appcast-windows.xml";
        
        public bool IsInitialized { get; private set; }
        
        private UpdateService()
        {
            AutoUpdater.CheckForUpdateEvent += OnCheckForUpdate;
        }
        
        /// <summary>
        /// Initialize and start checking for updates on app startup (silent)
        /// </summary>
        public void Start()
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12 | System.Net.SecurityProtocolType.Tls13;
                
                AutoUpdater.ShowSkipButton = false;
                AutoUpdater.ShowRemindLaterButton = false;
                AutoUpdater.RunUpdateAsAdmin = true;
                
                _isManualCheck = false;
                AutoUpdater.Start(AppCastUrl);
                IsInitialized = true;
                
                Debug.WriteLine($"UpdateService initialized with URL: {AppCastUrl}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to initialize UpdateService: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Manually check for updates — shows message if no update available
        /// </summary>
        public void CheckForUpdates()
        {
            try
            {
                _isManualCheck = true;
                AutoUpdater.Start(AppCastUrl);
            }
            catch (Exception ex)
            {
                _isManualCheck = false;
                Debug.WriteLine($"Error checking for updates: {ex.Message}");
            }
        }
        
        private void OnCheckForUpdate(UpdateInfoEventArgs args)
        {
            if (args.IsUpdateAvailable)
            {
                // Let AutoUpdater show its default update dialog
                AutoUpdater.ShowUpdateForm(args);
            }
            else if (_isManualCheck)
            {
                // Only show "no update" message on manual check
                MessageBox.Show(
                    "You are using the latest version.",
                    "No Updates Available",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            
            _isManualCheck = false;
        }
    }
}
