using Capstone_UI.Models;
using Capstone_UI.Services;
using Microsoft.VisualBasic;
using System;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Capstone_UI
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _rangerIdleTimer;
        private readonly object _visitorHomeContent;
        private readonly KeyboardHookService _keyboardHook = new();
        private static readonly TimeSpan RangerIdleTimeout = TimeSpan.FromMinutes(5);

        public MainWindow()
        {
            InitializeComponent();

            _visitorHomeContent = MainFrame.Content;

            _keyboardHook.Start();
            Closed += MainWindow_Closed;

            _rangerIdleTimer = new DispatcherTimer
            {
                Interval = RangerIdleTimeout
            };
            _rangerIdleTimer.Tick += RangerIdleTimer_Tick;

            AddHandler(
                PreviewMouseDownEvent,
                new MouseButtonEventHandler(RangerMouseActivityDetected),
                true);

            AddHandler(
                PreviewKeyDownEvent,
                new KeyEventHandler(RangerKeyActivityDetected),
                true);

            AddHandler(
                PreviewTouchDownEvent,
                new EventHandler<TouchEventArgs>(RangerTouchActivityDetected),
                true);
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            Closed -= MainWindow_Closed;
            _keyboardHook.Dispose();
        }

        private void Play_Button_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new GameSelection());
        }



        private void MainFrame_Navigated(object sender, NavigationEventArgs e)
        {
            SolidColorBrush redBrush = (TryFindResource("ExitRed") as SolidColorBrush)
                ?? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A6192E"));

            bool isRangerPage = IsRangerAreaPage(e.Content);

            if (isRangerPage)
            {
                ResetRangerIdleTimer();
                RangerButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                StopRangerIdleTimer();
                RangerButton.Visibility = Visibility.Visible;
            }

            if (e.Content is RangerTools)
            {
                // Ranger Tools home should be exited through the explicit Ranger Logout action.
                FooterActionButton.Visibility = Visibility.Collapsed;
                return;
            }

            FooterActionButton.Visibility = Visibility.Visible;

            if (MainFrame.CanGoBack)
            {
                FooterActionButton.Content = "⬅️ Back";
                FooterActionButton.Background = redBrush;
            }
            else
            {
                FooterActionButton.Content = "🛑 Exit Kiosk";
                FooterActionButton.Background = redBrush;
            }
        }

        private static bool IsRangerAreaPage(object? content)
        {
            return content is RangerTools
                || content is AnalyticsDashboard
                || content is GamePopularityPage
                || content is GameDetailPage
                || content is EducationalCategoriesPage
                || content is LeaderboardManagementPage
                || content is SystemDataPage;
        }

        private void RangerMouseActivityDetected(object sender, MouseButtonEventArgs e)
        {
            ResetRangerTimerIfActive();
        }

        private void RangerKeyActivityDetected(object sender, KeyEventArgs e)
        {
            ResetRangerTimerIfActive();
        }

        private void RangerTouchActivityDetected(object sender, TouchEventArgs e)
        {
            ResetRangerTimerIfActive();
        }

        private void ResetRangerTimerIfActive()
        {
            if (IsRangerAreaPage(MainFrame.Content))
            {
                ResetRangerIdleTimer();
            }
        }

        private void ResetRangerIdleTimer()
        {
            _rangerIdleTimer.Stop();
            _rangerIdleTimer.Start();
        }

        private void StopRangerIdleTimer()
        {
            _rangerIdleTimer.Stop();
        }

        private void RangerIdleTimer_Tick(object? sender, EventArgs e)
        {
            StopRangerIdleTimer();

            if (!IsRangerAreaPage(MainFrame.Content))
            {
                return;
            }

            ReturnToVisitorHome();
        }

        private void ReturnToVisitorHome()
        {
            MainFrame.Navigate(_visitorHomeContent);

            while (MainFrame.NavigationService?.RemoveBackEntry() != null)
            {
                // Remove Ranger/admin pages from navigation history.
            }
        }

        private void FooterActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (MainFrame.CanGoBack)
            {
                MainFrame.GoBack();
            }
            else
            {
                menuExitButton(sender, e);
            }
        }

        private void MainMenu_Button_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new MainWindow());
        }

        private void menuExitButton(object sender, RoutedEventArgs e)
        {
            try
            {
                KeyboardHelper.OpenTouchKeyboard();
                AdminAuth.RequestAppExit();
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }
        }

        private void logoExit(object sender, RoutedEventArgs e)
        {
            try
            {
                KeyboardHelper.OpenTouchKeyboard();
                AdminAuth.RequestAppExit();
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }
        }

        private void Ranger_Button_Click(object sender, RoutedEventArgs e)
        {
            bool isAuthenticated = false;

            try
            {
                KeyboardHelper.OpenTouchKeyboard();
                isAuthenticated = AdminAuth.VerifyAdminPassword();
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }

            if (!isAuthenticated)
            {
                return;
            }

            MainFrame.Navigate(new RangerTools());
        }

        private void TestErrorButton_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(
                "This is a test error message to verify error dialog behavior.",
                "Kiosk Error Test",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}