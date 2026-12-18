using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NothingHub.Config;
using NothingHub.ViewModels;

namespace NothingHub;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly AppConfig _config;
    private bool _forceClose;

    public MainWindow(MainViewModel viewModel, AppConfig config)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _config = config;
        DataContext = viewModel;
        Closing += OnWindowClosing;
        StateChanged += OnWindowStateChanged;
    }

    public void AllowClose() => _forceClose = true;

    private App App => (App)Application.Current;

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_forceClose) return;
        if (_config.Behavior.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            App.HideMainWindowToTray();
        }
        else
        {
            e.Cancel = true;
            App.ExitApplication();
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _config.Behavior.MinimizeToTrayOnClose)
            Dispatcher.BeginInvoke(new Action(() => App.HideMainWindowToTray()));
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed && WindowState != WindowState.Maximized)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        if (_config.Behavior.MinimizeToTrayOnClose) App.HideMainWindowToTray();
        else WindowState = WindowState.Minimized;
    }

    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string page }) _viewModel.SelectPage(page);
    }

    private async void Connect_Click(object sender, RoutedEventArgs e) => await _viewModel.ConnectAsync();
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await _viewModel.RefreshAsync();
    private async void RefreshDual_Click(object sender, RoutedEventArgs e) => await _viewModel.RefreshDualAsync();
    private void ResetEq_Click(object sender, RoutedEventArgs e) => _viewModel.ResetCustomEq();
    private async void ApplyEq_Click(object sender, RoutedEventArgs e) => await _viewModel.ApplyCustomEqAsync();
    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await _viewModel.CheckForUpdatesAsync();
    private async void UpdatePrimary_Click(object sender, RoutedEventArgs e) => await _viewModel.RunPrimaryUpdateActionAsync();
    private void DismissUpdate_Click(object sender, RoutedEventArgs e) => _viewModel.DismissUpdateBanner();
    private void OpenRelease_Click(object sender, RoutedEventArgs e) => OpenExternal(_viewModel.UpdateReleaseUrl);

    private void BluetoothSettings_Click(object sender, RoutedEventArgs e) => OpenExternal(_config.Links.BluetoothSettings);
    private void OpenRepo_Click(object sender, RoutedEventArgs e) => OpenExternal(_config.Links.Repository);

    private void OpenConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(AppConfigLoader.ConfigDirectory);
            OpenExternal(AppConfigLoader.ConfigDirectory);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, _config.App.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenExternal(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, _config.App.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
