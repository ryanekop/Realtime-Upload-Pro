using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Oauth2.v2;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using System.Linq;
using System.Diagnostics;

namespace Realtime_Upload_Pro.Services
{
    public class GoogleDriveService
    {
        private DriveService? _driveService;
        private Oauth2Service? _oauth2Service;
        private UserCredential? _credential;
        
        // Use DriveFile scope - only access files created by this app
        // This avoids "unverified app" warning in Google Console
        private readonly string[] _scopes = { 
            DriveService.Scope.DriveFile,
            Oauth2Service.Scope.UserinfoEmail 
        };
        private readonly string _appName = "Realtime Upload Pro";
        private readonly string _credPath;
        
        public string? UserEmail { get; private set; }
        public bool IsAuthenticated => _driveService != null && _credential != null;

        public GoogleDriveService()
        {
            _credPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), 
                "RealtimeUploadPro", 
                "google_token");
        }

        /// <summary>
        /// Try to load existing credentials from stored token (for app restart)
        /// </summary>
        public async Task<bool> TryLoadExistingCredentialsAsync(string clientId, string clientSecret)
        {
            try
            {
                // Check if credentials folder AND token file exist
                if (!Directory.Exists(_credPath))
                    return false;
                
                // Check if token file exists - if not, don't try to load (avoid opening browser)
                var tokenFile = Path.Combine(_credPath, "Google.Apis.Auth.OAuth2.Responses.TokenResponse-user");
                if (!File.Exists(tokenFile))
                {
                    Debug.WriteLine("No existing token file found, skipping auto-load");
                    return false;
                }
                
                var secrets = new ClientSecrets
                {
                    ClientId = clientId,
                    ClientSecret = clientSecret
                };

                // Try to load existing token - will NOT open browser since token file exists
                _credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    secrets,
                    _scopes,
                    "user",
                    CancellationToken.None,
                    new FileDataStore(_credPath, true));

                // Check if token is expired
                if (_credential.Token.IsStale)
                {
                    // Try to refresh
                    bool refreshed = await _credential.RefreshTokenAsync(CancellationToken.None);
                    if (!refreshed)
                    {
                        Debug.WriteLine("Token refresh failed");
                        return false;
                    }
                }

                // Initialize services
                _driveService = new DriveService(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = _credential,
                    ApplicationName = _appName,
                });
                
                _oauth2Service = new Oauth2Service(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = _credential,
                    ApplicationName = _appName,
                });
                
                var userInfo = await _oauth2Service.Userinfo.Get().ExecuteAsync();
                UserEmail = userInfo.Email;

                Debug.WriteLine($"Loaded existing credentials for: {UserEmail}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load existing credentials: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> AuthenticateAsync(string clientId, string clientSecret, CancellationToken cancellationToken = default)
        {
            try
            {
                var secrets = new ClientSecrets
                {
                    ClientId = clientId,
                    ClientSecret = clientSecret
                };

                _credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    secrets,
                    _scopes,
                    "user",
                    cancellationToken,
                    new FileDataStore(_credPath, true));

                _driveService = new DriveService(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = _credential,
                    ApplicationName = _appName,
                });
                
                // Get user email
                _oauth2Service = new Oauth2Service(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = _credential,
                    ApplicationName = _appName,
                });
                
                var userInfo = await _oauth2Service.Userinfo.Get().ExecuteAsync(cancellationToken);
                UserEmail = userInfo.Email;

                return true;
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("Authentication was cancelled");
                return false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Authentication error: {ex.Message}");
                return false;
            }
        }
        
        public async Task SignOutAsync()
        {
            try
            {
                if (_credential != null)
                {
                    await _credential.RevokeTokenAsync(CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Token revoke error (ignoring): {ex.Message}");
            }
            
            // Delete stored token
            try
            {
                if (Directory.Exists(_credPath))
                {
                    Directory.Delete(_credPath, true);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Token delete error: {ex.Message}");
            }
            
            _driveService = null;
            _oauth2Service = null;
            _credential = null;
            UserEmail = null;
        }

        public async Task<List<Google.Apis.Drive.v3.Data.File>> ListFoldersAsync(string parentId = "root")
        {
            if (_driveService == null) throw new InvalidOperationException("Not authenticated");

            var request = _driveService.Files.List();
            request.Q = $"mimeType = 'application/vnd.google-apps.folder' and '{parentId}' in parents and trashed = false";
            request.Fields = "nextPageToken, files(id, name, parents)";
            
            var result = await request.ExecuteAsync();
            return result.Files?.ToList() ?? new List<Google.Apis.Drive.v3.Data.File>();
        }

        public async Task<string?> UploadFileAsync(string filePath, string parentId, IProgress<long> progress)
        {
            if (_driveService == null) throw new InvalidOperationException("Not authenticated");
            if (!File.Exists(filePath)) return null;

            var fileMetadata = new Google.Apis.Drive.v3.Data.File()
            {
                Name = Path.GetFileName(filePath),
                Parents = new List<string> { parentId }
            };

            using var stream = new FileStream(filePath, FileMode.Open);
            var request = _driveService.Files.Create(fileMetadata, stream, GetMimeType(filePath));
            request.Fields = "id, webViewLink";
            
            request.ProgressChanged += (p) =>
            {
                progress.Report(p.BytesSent);
            };

            var uploadResult = await request.UploadAsync();

            if (uploadResult.Exception != null)
                throw uploadResult.Exception;

            return request.ResponseBody?.Id;
        }
        
        public async Task<string?> CreatePublicLinkAsync(string fileId)
        {
            if (_driveService == null) return null;

            // 1. Create permission
            var permission = new Google.Apis.Drive.v3.Data.Permission()
            {
                Type = "anyone",
                Role = "reader"
            };
            
            await _driveService.Permissions.Create(permission, fileId).ExecuteAsync();

            // 2. Get link
            var request = _driveService.Files.Get(fileId);
            request.Fields = "webViewLink, webContentLink";
            var file = await request.ExecuteAsync();
            
            return file.WebViewLink;
        }
        
        /// <summary>
        /// Create a new folder in Google Drive
        /// </summary>
        public async Task<string?> CreateFolderAsync(string folderName, string parentId = "root")
        {
            if (_driveService == null) throw new InvalidOperationException("Not authenticated");
            
            var fileMetadata = new Google.Apis.Drive.v3.Data.File()
            {
                Name = folderName,
                MimeType = "application/vnd.google-apps.folder",
                Parents = new List<string> { parentId }
            };
            
            var request = _driveService.Files.Create(fileMetadata);
            request.Fields = "id";
            var file = await request.ExecuteAsync();
            
            return file.Id;
        }
        
        /// <summary>
        /// Make a folder publicly accessible and return the link
        /// </summary>
        public async Task<string?> MakeFolderPublicAsync(string folderId)
        {
            if (_driveService == null) return null;

            // 1. Create public permission
            var permission = new Google.Apis.Drive.v3.Data.Permission()
            {
                Type = "anyone",
                Role = "reader"
            };
            
            await _driveService.Permissions.Create(permission, folderId).ExecuteAsync();

            // 2. Get folder link
            var request = _driveService.Files.Get(folderId);
            request.Fields = "webViewLink";
            var file = await request.ExecuteAsync();
            
            return file.WebViewLink;
        }

        private string GetMimeType(string fileName)
        {
            string ext = Path.GetExtension(fileName).ToLower();
            return ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".raw" or ".cr2" or ".nef" or ".arw" => "application/octet-stream", 
                _ => "application/octet-stream"
            };
        }
    }
}
