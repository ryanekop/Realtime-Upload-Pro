using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Realtime_Upload_Pro.Services
{
    public class ShortLinkService
    {
        private readonly HttpClient _httpClient;
        
        // TinyURL API endpoint - same as Swift version
        private const string TinyURLApi = "https://tinyurl.com/api-create.php";
        
        public ShortLinkService()
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        }
        
        /// <summary>
        /// Create a TinyURL shortlink with custom alias
        /// Uses same endpoint as Swift version: api-create.php?url=...&alias=...
        /// </summary>
        public async Task<(bool Success, string? ShortUrl, string? ErrorMessage)> CreateShortLinkAsync(string longUrl, string customAlias)
        {
            try
            {
                // Use strict encoding like Swift version
                // Only alphanumerics and unreserved characters
                string encodedUrl = StrictEncode(longUrl);
                string encodedAlias = StrictEncode(customAlias);
                
                // Build URL exactly like Swift: api-create.php?url=ENCODED_URL&alias=ENCODED_ALIAS
                string apiUrl = $"{TinyURLApi}?url={encodedUrl}";
                if (!string.IsNullOrEmpty(encodedAlias))
                {
                    apiUrl += $"&alias={encodedAlias}";
                }
                
                Debug.WriteLine($"TinyURL Request: {apiUrl}");
                
                // Simple GET request like Swift version
                var response = await _httpClient.GetStringAsync(apiUrl);
                
                Debug.WriteLine($"TinyURL Response: {response}");
                
                // Check for error response
                if (response.StartsWith("Error", StringComparison.OrdinalIgnoreCase))
                {
                    // Parse error message
                    string errorMsg = response;
                    if (response.Contains(": "))
                    {
                        errorMsg = response.Substring(response.IndexOf(": ") + 2).Trim();
                    }
                    
                    // Detect alias duplicate
                    if (response.Contains("taken", StringComparison.OrdinalIgnoreCase) ||
                        response.Contains("exists", StringComparison.OrdinalIgnoreCase))
                    {
                        return (false, null, $"Alias '{customAlias}' sudah digunakan. Coba alias lain.");
                    }
                    
                    return (false, null, errorMsg);
                }
                
                // Success - response is the shortened URL
                if (response.StartsWith("https://tinyurl.com", StringComparison.OrdinalIgnoreCase) ||
                    response.StartsWith("http://tinyurl.com", StringComparison.OrdinalIgnoreCase))
                {
                    return (true, response.Trim(), null);
                }
                
                return (false, null, $"Response tidak valid: {response}");
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"TinyURL error: {ex.Message}");
                return (false, null, $"Koneksi gagal: {ex.Message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"TinyURL error: {ex.Message}");
                return (false, null, ex.Message);
            }
        }
        
        /// <summary>
        /// Strict URL encoding - only alphanumerics and unreserved characters
        /// Matches Swift: CharacterSet.alphanumerics + "-._~"
        /// </summary>
        private static string StrictEncode(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            
            var sb = new StringBuilder();
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '.' || c == '_' || c == '~')
                {
                    sb.Append(c);
                }
                else
                {
                    // Percent encode
                    foreach (byte b in Encoding.UTF8.GetBytes(c.ToString()))
                    {
                        sb.Append($"%{b:X2}");
                    }
                }
            }
            return sb.ToString();
        }
    }
}
