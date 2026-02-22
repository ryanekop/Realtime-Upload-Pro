using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Realtime_Upload_Pro.Services;

namespace Realtime_Upload_Pro.ViewModels
{
    public class BreadcrumbItem : ObservableObject
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public bool IsLast { get; set; }
    }
    
    public class FolderItem : ObservableObject
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
    }
    
    public partial class FolderPickerViewModel : ObservableObject
    {
        private readonly GoogleDriveService _driveService;
        private readonly Action<string, string> _onFolderSelected;
        private readonly Window _dialogWindow;
        
        [ObservableProperty] private bool _isLoading = false;
        [ObservableProperty] private bool _isEmpty = false;
        [ObservableProperty] private bool _hasFolders = false;
        [ObservableProperty] private FolderItem? _selectedFolder;
        [ObservableProperty] private string _currentFolderDisplayName = "My Drive";
        [ObservableProperty] private string _currentFolderId = "root";
        
        // The folder that will be selected when user clicks "Pilih Folder Ini"
        [ObservableProperty] private string _selectionId = "root";
        [ObservableProperty] private string _selectionDisplayName = "My Drive";
        
        public ObservableCollection<BreadcrumbItem> BreadcrumbPath { get; } = new();
        public ObservableCollection<FolderItem> Folders { get; } = new();
        
        public FolderPickerViewModel(GoogleDriveService driveService, Window dialogWindow, Action<string, string> onFolderSelected)
        {
            _driveService = driveService;
            _dialogWindow = dialogWindow;
            _onFolderSelected = onFolderSelected;
            
            // Initialize with root
            BreadcrumbPath.Add(new BreadcrumbItem { Id = "root", Name = "📁 My Drive", IsLast = true });
            
            // Load root folders
            _ = LoadFoldersAsync("root");
        }
        
        /// <summary>
        /// Called when user single-clicks a folder in the list
        /// </summary>
        public void OnFolderSelected(FolderItem folder)
        {
            if (folder != null)
            {
                SelectionId = folder.Id;
                SelectionDisplayName = folder.Name;
            }
        }
        
        private async Task LoadFoldersAsync(string folderId)
        {
            IsLoading = true;
            IsEmpty = false;
            HasFolders = false;
            
            // Clear must happen on UI thread
            Application.Current.Dispatcher.Invoke(() =>
            {
                Folders.Clear();
            });
            
            SelectedFolder = null;
            
            // Reset selection to current folder when navigating
            SelectionId = folderId;
            SelectionDisplayName = CurrentFolderDisplayName;
            
            try
            {
                var folders = await _driveService.ListFoldersAsync(folderId);
                
                // Add items on UI thread
                Application.Current.Dispatcher.Invoke(() =>
                {
                    foreach (var folder in folders)
                    {
                        Folders.Add(new FolderItem { Id = folder.Id, Name = folder.Name });
                    }
                });
                
                IsEmpty = Folders.Count == 0;
                HasFolders = Folders.Count > 0;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading folders: {ex.Message}");
                IsEmpty = true;
            }
            finally
            {
                IsLoading = false;
            }
        }
        
        [RelayCommand]
        private async Task NavigateToFolder(FolderItem folder)
        {
            if (folder == null) return;
            
            CurrentFolderId = folder.Id;
            CurrentFolderDisplayName = folder.Name;
            
            // Update breadcrumb - mark all as not last, add new item
            foreach (var item in BreadcrumbPath)
            {
                item.IsLast = false;
            }
            BreadcrumbPath.Add(new BreadcrumbItem { Id = folder.Id, Name = folder.Name, IsLast = true });
            
            await LoadFoldersAsync(folder.Id);
        }
        
        [RelayCommand]
        private async Task NavigateToBreadcrumb(BreadcrumbItem item)
        {
            if (item == null) return;
            
            // Find index and remove all items after it
            int index = -1;
            for (int i = 0; i < BreadcrumbPath.Count; i++)
            {
                if (BreadcrumbPath[i].Id == item.Id)
                {
                    index = i;
                    break;
                }
            }
            
            if (index >= 0)
            {
                // Remove items after this one
                while (BreadcrumbPath.Count > index + 1)
                {
                    BreadcrumbPath.RemoveAt(BreadcrumbPath.Count - 1);
                }
                
                // Mark as last
                foreach (var bc in BreadcrumbPath) bc.IsLast = false;
                BreadcrumbPath[index].IsLast = true;
                
                CurrentFolderId = item.Id;
                CurrentFolderDisplayName = item.Name.Replace("📁 ", "");
                
                await LoadFoldersAsync(item.Id);
            }
        }
        
        [RelayCommand]
        private async Task CreateFolder()
        {
            // Show input dialog for folder name
            var dialog = new InputDialog("Buat Folder Baru", "Nama folder:", "Folder Baru");
            dialog.Owner = _dialogWindow;
            
            if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.InputValue))
            {
                IsLoading = true;
                try
                {
                    string? newFolderId = await _driveService.CreateFolderAsync(dialog.InputValue, CurrentFolderId);
                    if (newFolderId != null)
                    {
                        // Refresh the folder list
                        await LoadFoldersAsync(CurrentFolderId);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error creating folder: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    IsLoading = false;
                }
            }
        }
        
        [RelayCommand]
        private void SelectFolder()
        {
            try
            {
                // Store values before closing
                string selectedId = SelectionId;
                string selectedName = SelectionDisplayName;
                
                // Close dialog first
                _dialogWindow.DialogResult = true;
                _dialogWindow.Close();
                
                // Then invoke callback asynchronously to avoid UI measurement issues
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    _onFolderSelected(selectedId, selectedName);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error selecting folder: {ex.Message}");
            }
        }
    }
}
