using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using RevitDiscordPresence.Config;

namespace RevitDiscordPresence.UI
{
    /// <summary>Small settings dialog, built in code (no XAML).</summary>
    internal sealed class SettingsWindow : Window
    {
        private readonly Settings _settings;
        private readonly TextBox _clientId = new TextBox { Width = 260 };
        private readonly TextBox _idle = new TextBox { Width = 60 };
        private readonly TextBox _slides = new TextBox { Width = 60 };
        private readonly CheckBox _background = new CheckBox { Content = "Count Revit in the background as idle" };
        private readonly CheckBox _hooks = new CheckBox { Content = "Show Align, Move, Copy... as tools (needs a Revit restart)" };

        private readonly CheckBox _revitIcons = new CheckBox { Content = "Show Revit's own icons (export them and upload them to Discord first)" };

        public SettingsWindow(Settings settings, IntPtr owner)
        {
            _settings = settings;
            Title = "Discord Presence settings";
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = owner == IntPtr.Zero ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
            if (owner != IntPtr.Zero) new WindowInteropHelper(this).Owner = owner;

            _clientId.Text = settings.ClientId;
            _idle.Text = settings.IdleMinutes.ToString();
            _slides.Text = settings.SlideshowSeconds.ToString();
            _background.IsChecked = settings.IdleWhenRevitInBackground;
            _hooks.IsChecked = settings.HookCommands;
            _revitIcons.IsChecked = settings.UseRevitIcons;
            _revitIcons.IsEnabled = settings.RevitIcons.Count > 0;

            var grid = new Grid { Margin = new Thickness(16) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;

            void AddRow(string label, UIElement control)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var text = new TextBlock { Text = label, Margin = new Thickness(0, 4, 12, 4), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(text, row);
                grid.Children.Add(text);
                if (control is FrameworkElement fe) fe.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(control, row);
                Grid.SetColumn(control, 1);
                grid.Children.Add(control);
                row++;
            }

            void AddWide(UIElement control)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                if (control is FrameworkElement fe) fe.Margin = new Thickness(0, 6, 0, 0);
                Grid.SetRow(control, row);
                Grid.SetColumnSpan(control, 2);
                grid.Children.Add(control);
                row++;
            }

            AddRow("Discord Application ID", _clientId);
            AddRow("Idle after (minutes)", _idle);
            AddRow("Seconds per idle slide", _slides);
            AddWide(_background);
            AddWide(_hooks);
            AddWide(_revitIcons);

            var portal = new TextBlock { Margin = new Thickness(0, 10, 0, 0) };
            var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Open the Discord developer portal"));
            link.Click += (s, e) => Open("https://discord.com/developers/applications");
            portal.Inlines.Add(link);
            AddWide(portal);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = "Save", Width = 80, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true };
            ok.Click += (s, e) => Save();
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            AddWide(buttons);

            Content = grid;
        }

        private void Save()
        {
            _settings.ClientId = _clientId.Text.Trim();
            if (int.TryParse(_idle.Text, out int idle)) _settings.IdleMinutes = idle;
            if (int.TryParse(_slides.Text, out int slides)) _settings.SlideshowSeconds = slides;
            _settings.IdleWhenRevitInBackground = _background.IsChecked == true;
            _settings.HookCommands = _hooks.IsChecked == true;
            _settings.UseRevitIcons = _revitIcons.IsChecked == true;
            _settings.Normalize();
            _settings.Save();
            DialogResult = true;
        }

        internal static void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Error("Open " + target, ex); }
        }
    }
}
