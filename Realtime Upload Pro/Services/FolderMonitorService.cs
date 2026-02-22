using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Realtime_Upload_Pro.Services
{
    public enum FileFilterType
    {
        JpegOnly,
        RawOnly,
        Both
    }

    public class FolderMonitorService : IDisposable
    {
        private FileSystemWatcher? _watcher;
        private readonly Action<string> _onFileDetected;
        
        public FolderMonitorService(Action<string> onFileDetected)
        {
            _onFileDetected = onFileDetected;
        }

        public void StartMonitoring(string path, FileFilterType filterType)
        {
            if (_watcher != null) StopMonitoring();

            if (!Directory.Exists(path))
            {
                throw new DirectoryNotFoundException($"Directory not found: {path}");
            }

            _watcher = new FileSystemWatcher(path);
            _watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.Size;
            
            // We can't strict filter multiple extensions easily with one watcher if we want specific extensions like .jpg AND .cr2
            // Simplest is to watch *.* and filter in the event handler
            _watcher.Filter = "*.*";
            _watcher.IncludeSubdirectories = false; // Only watch direct folder
            
            // Handle Created event (normal file creation)
            _watcher.Created += (s, e) => OnFileCreated(e.FullPath, filterType);
            
            // Handle Renamed event (copy/paste often uses rename from temp location)
            _watcher.Renamed += (s, e) => OnFileCreated(e.FullPath, filterType);
            
            // Handle Changed event (for files that are created then written to)
            _watcher.Changed += (s, e) => OnFileChanged(e.FullPath, filterType);
            
            _watcher.EnableRaisingEvents = true;
        }
        
        private System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> _processedFiles = new();
        
        private async void OnFileChanged(string filePath, FileFilterType filterType)
        {
            if (!IsFileMatch(filePath, filterType)) return;
            
            // Debounce: Only process if not recently processed (within 5 seconds)
            var now = DateTime.Now;
            if (_processedFiles.TryGetValue(filePath, out var lastProcessed))
            {
                if ((now - lastProcessed).TotalSeconds < 5) return;
            }
            
            // Wait for file to be fully written
            if (await WaitForFileAccess(filePath))
            {
                _processedFiles[filePath] = now;
                _onFileDetected?.Invoke(filePath);
            }
        }

        public void StopMonitoring()
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
                _watcher = null;
            }
        }

        private async void OnFileCreated(string filePath, FileFilterType filterType)
        {
            if (!IsFileMatch(filePath, filterType)) return;

            // Debounce: Only process if not recently processed (within 5 seconds)
            var now = DateTime.Now;
            if (_processedFiles.TryGetValue(filePath, out var lastProcessed))
            {
                if ((now - lastProcessed).TotalSeconds < 5) return;
            }

            // Wait for file lock release (stability check)
            if (await WaitForFileAccess(filePath))
            {
                _processedFiles[filePath] = now;
                _onFileDetected?.Invoke(filePath);
            }
        }

        private bool IsFileMatch(string filePath, FileFilterType filterType)
        {
            var ext = Path.GetExtension(filePath).ToLower();
            bool isJpeg = ext == ".jpg" || ext == ".jpeg";
            bool isRaw = ext == ".arw" || ext == ".cr2" || ext == ".cr3" || ext == ".nef" || ext == ".nrw" || ext == ".raf" || ext == ".dng" || ext == ".rw2"; // Common RAW formats

            return filterType switch
            {
                FileFilterType.JpegOnly => isJpeg,
                FileFilterType.RawOnly => isRaw,
                FileFilterType.Both => isJpeg || isRaw,
                _ => false
            };
        }

        private async Task<bool> WaitForFileAccess(string filePath, int maxRetries = 20, int delayMs = 500)
        {
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    using (var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (stream.Length > 0) return true;
                    }
                }
                catch (IOException)
                {
                    // File is locked
                }
                
                await Task.Delay(delayMs);
            }
            return false;
        }

        public void Dispose()
        {
            StopMonitoring();
        }
    }
}
