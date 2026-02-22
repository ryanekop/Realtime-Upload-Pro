using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Navigation;

namespace Realtime_Upload_Pro
{
    public partial class MainWindow : Window
    {
        private const int WM_MOUSEHWHEEL = 0x020E;
        
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new ViewModels.MainViewModel();
            
            // Subscribe to log changes for autoscroll
            if (DataContext is ViewModels.MainViewModel vm)
            {
                vm.Logs.CollectionChanged += Logs_CollectionChanged;
            }
        }
        
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            
            // Hook into Windows message loop for horizontal scroll support
            var source = PresentationSource.FromVisual(this) as HwndSource;
            source?.AddHook(WndProc);
        }
        
        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Handle horizontal mouse wheel (touchpad horizontal scroll)
            if (msg == WM_MOUSEHWHEEL)
            {
                // Get scroll delta from wParam (high-order word)
                int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
                
                // Scroll the app launcher ScrollViewer horizontally
                if (AppScrollViewer != null)
                {
                    AppScrollViewer.ScrollToHorizontalOffset(AppScrollViewer.HorizontalOffset + delta * 0.5);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }
        
        private void Logs_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // Autoscroll to bottom when new items are added
            if (e.Action == NotifyCollectionChangedAction.Add && LogListView.Items.Count > 0)
            {
                // Use Dispatcher.BeginInvoke to ensure scroll happens after UI updates
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
                {
                    try
                    {
                        var lastItem = LogListView.Items[LogListView.Items.Count - 1];
                        LogListView.ScrollIntoView(lastItem);
                    }
                    catch
                    {
                        // Ignore scroll errors when ItemsControl is in inconsistent state
                    }
                }));
            }
        }

        private void BtnLanguage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.ContextMenu != null)
            {
                btn.ContextMenu.PlacementTarget = btn;
                btn.ContextMenu.IsOpen = true;
            }
        }

        private void EnglishMenuItem_Click(object sender, RoutedEventArgs e)
        {
            ChangeLanguage("en-US");
        }

        private void IndonesianMenuItem_Click(object sender, RoutedEventArgs e)
        {
            ChangeLanguage("id-ID");
        }

        private void ChangeLanguage(string culture)
        {
            var dict = new ResourceDictionary();
            dict.Source = new Uri($"Resources/Strings.{culture}.xaml", UriKind.Relative);
            
            // Remove old localization and add new
            var app = Application.Current;
            for (int i = app.Resources.MergedDictionaries.Count - 1; i >= 0; i--)
            {
                var rd = app.Resources.MergedDictionaries[i];
                if (rd.Source != null && rd.Source.ToString().Contains("Strings."))
                {
                    app.Resources.MergedDictionaries.RemoveAt(i);
                }
            }
            app.Resources.MergedDictionaries.Add(dict);
            
            // Save language preference
            Services.SettingsService.SaveLanguage(culture);
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }
        
        private void AppScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Enable horizontal scroll with vertical mouse wheel/touchpad
            // This handles the case when user scrolls vertically over the app launcher area
            if (sender is ScrollViewer sv)
            {
                double scrollAmount = e.Delta * 0.5;
                sv.ScrollToHorizontalOffset(sv.HorizontalOffset - scrollAmount);
                e.Handled = true;
            }
        }
    }
}