using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Realtime_Upload_Pro
{
    public partial class FolderPickerDialog : Window
    {
        public FolderPickerDialog()
        {
            InitializeComponent();
        }
        
        private void FolderListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // When user single-clicks a folder, update the selection in ViewModel
            if (DataContext is ViewModels.FolderPickerViewModel vm && FolderListView.SelectedItem is ViewModels.FolderItem folder)
            {
                vm.OnFolderSelected(folder);
            }
        }
        
        private void FolderListView_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is ViewModels.FolderPickerViewModel vm && vm.SelectedFolder != null)
            {
                vm.NavigateToFolderCommand.Execute(vm.SelectedFolder);
            }
        }
        
        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
