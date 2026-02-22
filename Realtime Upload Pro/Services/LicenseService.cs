using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Realtime_Upload_Pro.Services
{
    public interface ILicenseService
    {
        Task<LicenseActivationResult> ValidateLicenseAsync(string licenseKey);
        Task<LicenseCheckResult> CheckLicenseAsync();
        bool IsLicensed();
        string GetHardwareId();
        string? GetStoredLicenseKey();
        void RevokeLicense();
    }
    
    public enum LicenseCheckResult
    {
        Valid,           // License is valid on this device
        Locked,          // License is active on another device
        Invalid,         // License key not found in server
        NoLicense,       // No local license stored
        NetworkError     // Could not reach server (allow offline)
    }
    
    public class LicenseActivationResult
    {
        public bool Success { get; set; }
        public string ErrorType { get; set; } = "";
        public string Message { get; set; } = "";
    }

    public class LicenseService : ILicenseService
    {
        private const string ActivateEndpoint = "https://license.ryanekoapp.web.id/api/license/activate";
        private const string VerifyEndpoint = "https://license.ryanekoapp.web.id/api/license/verify";
        private readonly string _licenseFilePath;
        private readonly HttpClient _httpClient;

        public LicenseService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _licenseFilePath = Path.Combine(appData, "RealtimeUploadPro", "license.dat");
            Directory.CreateDirectory(Path.GetDirectoryName(_licenseFilePath)!);
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        }

        public string GetHardwareId()
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "wmic",
                        Arguments = "csproduct get uuid",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                
                var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length >= 2)
                {
                    var id = lines[1].Trim();
                    if (!string.IsNullOrWhiteSpace(id) && id != "00000000-0000-0000-0000-000000000000")
                    {
                        return id;
                    }
                }
            }
            catch
            {
                // Fallback
            }

            // Fallback: Registry MachineGuid (Standard, supports VMs like Parallels)
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
                if (key != null)
                {
                    var id = key.GetValue("MachineGuid") as string;
                    if (!string.IsNullOrEmpty(id))
                    {
                        return id;
                    }
                }
            }
            catch
            {
                // Last resort
            }
            
            return "GENERIC-WINDOWS-ID";
        }
        


        public bool IsLicensed()
        {
            if (!File.Exists(_licenseFilePath)) return false;

            try
            {
                var protectedData = File.ReadAllBytes(_licenseFilePath);
                var json = Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(protectedData, null, DataProtectionScope.CurrentUser));
                
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty("LicenseKey", out _);
            }
            catch
            {
                return false;
            }
        }
        
        public string? GetStoredLicenseKey()
        {
            if (!File.Exists(_licenseFilePath)) return null;

            try
            {
                var protectedData = File.ReadAllBytes(_licenseFilePath);
                var json = Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(protectedData, null, DataProtectionScope.CurrentUser));
                
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("LicenseKey", out var keyElement))
                {
                    return keyElement.GetString();
                }
            }
            catch
            {
                // Corrupted file
            }
            return null;
        }

        /// <summary>
        /// Activate a new license key
        /// </summary>
        public async Task<LicenseActivationResult> ValidateLicenseAsync(string licenseKey)
        {
            var deviceId = GetHardwareId();
            var normalizedKey = licenseKey.Trim().ToUpper();
            
            try
            {
                var requestBody = new
                {
                    serial_key = normalizedKey,
                    device_id = deviceId,
                    device_type = "Windows"
                };
                
                var jsonContent = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                
                Debug.WriteLine($"License Activation Request: {jsonContent}");
                
                var response = await _httpClient.PostAsync(ActivateEndpoint, content);
                var responseText = await response.Content.ReadAsStringAsync();
                
                Debug.WriteLine($"License Activation Response: {responseText}");
                
                using var doc = JsonDocument.Parse(responseText);
                var success = false;
                var message = "";
                
                if (doc.RootElement.TryGetProperty("success", out var successElement))
                    success = successElement.GetBoolean();
                if (doc.RootElement.TryGetProperty("message", out var msgElement))
                    message = msgElement.GetString() ?? "";
                
                if (success)
                {
                    SaveLicense(normalizedKey);
                    return new LicenseActivationResult { Success = true };
                }
                
                // Map error based on message (same as Mac version)
                var errorType = MapErrorToType(message);
                
                Debug.WriteLine($"License Error: {message}");
                return new LicenseActivationResult 
                { 
                    Success = false, 
                    ErrorType = errorType,
                    Message = message 
                };
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"License network error: {ex.Message}");
                return new LicenseActivationResult 
                { 
                    Success = false, 
                    ErrorType = "Network",
                    Message = ex.Message
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"License validation error: {ex.Message}");
                return new LicenseActivationResult 
                { 
                    Success = false, 
                    ErrorType = "Generic",
                    Message = ex.Message
                };
            }
        }
        
        /// <summary>
        /// Check if stored license is still valid (called on app startup)
        /// </summary>
        public async Task<LicenseCheckResult> CheckLicenseAsync()
        {
            var storedKey = GetStoredLicenseKey();
            if (string.IsNullOrEmpty(storedKey)) return LicenseCheckResult.NoLicense;
            
            var deviceId = GetHardwareId();
            
            try
            {
                var requestBody = new
                {
                    serial_key = storedKey,
                    device_id = deviceId
                };
                
                var jsonContent = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                
                Debug.WriteLine($"License Verify Request: {jsonContent}");
                
                var response = await _httpClient.PostAsync(VerifyEndpoint, content);
                var responseText = await response.Content.ReadAsStringAsync();
                
                Debug.WriteLine($"License Verify Response: {responseText}");
                
                using var doc = JsonDocument.Parse(responseText);
                var success = false;
                var message = "";
                
                if (doc.RootElement.TryGetProperty("success", out var successElement))
                    success = successElement.GetBoolean();
                if (doc.RootElement.TryGetProperty("valid", out var validElement))
                    success = success || validElement.GetBoolean();
                if (doc.RootElement.TryGetProperty("message", out var msgElement))
                    message = msgElement.GetString() ?? "";
                
                if (success)
                    return LicenseCheckResult.Valid;
                
                // Check if locked/mismatch (same logic as Mac)
                var msgLower = message.ToLower();
                if (msgLower.Contains("mismatch") || msgLower.Contains("locked"))
                    return LicenseCheckResult.Locked;
                
                return LicenseCheckResult.Invalid;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"License verify error: {ex.Message}");
                return LicenseCheckResult.NetworkError;
            }
        }
        
        /// <summary>
        /// Map error message to localized error type (same as Mac mapErrorToLocalizedKey)
        /// </summary>
        private string MapErrorToType(string message)
        {
            var msg = message.ToLower();
            
            if (msg.Contains("invalid") || msg.Contains("not found"))
                return "NotFound";
            else if (msg.Contains("already") || msg.Contains("another device"))
                return "AlreadyUsed";
            else if (msg.Contains("locked") || msg.Contains("mismatch"))
                return "Locked";
            else if (msg.Contains("revoked"))
                return "Revoked";
            else
                return "Generic";
        }
        
        /// <summary>
        /// Revoke local license (used when server reports Locked/Invalid)
        /// </summary>
        public void RevokeLicense()
        {
            try
            {
                if (File.Exists(_licenseFilePath))
                {
                    File.Delete(_licenseFilePath);
                    Debug.WriteLine("License revoked - local file deleted");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to revoke license: {ex.Message}");
            }
        }

        private void SaveLicense(string licenseKey)
        {
            var data = JsonSerializer.Serialize(new { LicenseKey = licenseKey, Date = DateTime.UtcNow });
            var bytes = Encoding.UTF8.GetBytes(data);
            var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_licenseFilePath, protectedBytes);
        }
    }
}

