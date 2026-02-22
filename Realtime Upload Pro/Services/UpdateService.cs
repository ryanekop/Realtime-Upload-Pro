using System;
using System.Diagnostics;
using AutoUpdaterDotNET;

namespace Realtime_Upload_Pro.Services
{
    public class UpdateService
    {
        private static UpdateService? _instance;
        
        // Singleton instance
        public static UpdateService Instance => _instance ??= new UpdateService();
        
        // AppCast URL - AutoUpdater.NET XML format
        private const string AppCastUrl = "https://gist.githubusercontent.com/ryanekop/aa7d8cbca504f968884a9d7ae4fd5fe6/raw/realtimeuploadpro-autoupdater.xml";
        
        public bool IsInitialized { get; private set; }
        
        private UpdateService() { }
        
        /// <summary>
        /// Initialize and start checking for updates on app startup
        /// </summary>
        public void Start()
        {
            try
            {
                // Ensure TLS 1.2 is used for HTTPS connections
                System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12 | System.Net.SecurityProtocolType.Tls13;
                
                // Configure AutoUpdater - no changelog, no skip/remind later
                AutoUpdater.ShowSkipButton = false;
                AutoUpdater.ShowRemindLaterButton = false;
                AutoUpdater.RunUpdateAsAdmin = true;
                
                // Start checking for updates
                AutoUpdater.Start(AppCastUrl);
                IsInitialized = true;
                
                Debug.WriteLine($"UpdateService initialized with URL: {AppCastUrl}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to initialize UpdateService: {ex.Message}");
                Debug.WriteLine($"Stack trace: {ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// Manually check for updates (called from UI)
        /// </summary>
        public void CheckForUpdates()
        {
            try
            {
                AutoUpdater.Start(AppCastUrl);
                Debug.WriteLine("Manual update check triggered.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error checking for updates: {ex.Message}");
            }
        }
    }
}
