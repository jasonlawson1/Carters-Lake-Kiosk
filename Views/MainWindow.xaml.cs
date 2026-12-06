using Capstone_UI.Models;
using Capstone_UI.Services;
using Microsoft.VisualBasic;
using System;
using System.Linq;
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
        private readonly DispatcherTimer _idleTimer;
        private readonly KeyboardHookService _keyboardHook = new();

        // How long a page can sit untouched before the kiosk returns to the visitor home screen
        private static readonly TimeSpan RangerIdleTimeout = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan VisitorIdleTimeout = TimeSpan.FromSeconds(90); 
        private bool _idlePaused;

        public MainWindow()
        {
            InitializeComponent();

            _keyboardHook.Start();
            Closed += MainWindow_Closed;

            _idleTimer = new DispatcherTimer();
            _idleTimer.Tick += IdleTimer_Tick;

            // handledEventsToo: true -> still hears input that a button or textbox already handled
            AddHandler(
                PreviewMouseDownEvent,
                new MouseButtonEventHandler(MouseActivityDetected),
                true);

            AddHandler(
                PreviewKeyDownEvent,
                new KeyEventHandler(KeyActivityDetected),
                true);

            AddHandler(
                PreviewTouchDownEvent,
                new EventHandler<TouchEventArgs>(TouchActivityDetected),
                true);
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            Closed -= MainWindow_Closed;
            _idleTimer.Stop();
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

            // Every page change starts a fresh countdown (or stops it on the home screen)
            ResetIdleTimer();

            bool isRangerPage = IsRangerAreaPage(e.Content);
            RangerButton.Visibility = isRangerPage ? Visibility.Collapsed : Visibility.Visible;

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

        // ---------- Idle timeout ----------

        private void MouseActivityDetected(object sender, MouseButtonEventArgs e) => ResetIdleTimer();
        private void KeyActivityDetected(object sender, KeyEventArgs e) => ResetIdleTimer();
        private void TouchActivityDetected(object sender, TouchEventArgs e) => ResetIdleTimer();

        // Ranger pages: 5 minutes. Visitor pages: 90 seconds. Home screen: no timeout.
        // Home is the first page in the navigation history, so "can't go back" means we're home
        // (the same rule the footer uses to show "Exit Kiosk" instead of "Back").
        private TimeSpan? GetIdleTimeout(object? content)
        {
            if (!MainFrame.CanGoBack)
                return null;

            return IsRangerAreaPage(content) ? RangerIdleTimeout : VisitorIdleTimeout;
        }

        // Restarts the countdown for whatever page is showing
        private void ResetIdleTimer()
        {
            _idleTimer.Stop();

            if (_idlePaused)
                return;

            TimeSpan? timeout = GetIdleTimeout(MainFrame.Content);
            if (timeout == null)
                return;   // home screen: nothing to time out

            _idleTimer.Interval = timeout.Value;
            _idleTimer.Start();
        }

        private void IdleTimer_Tick(object? sender, EventArgs e)
        {
            _idleTimer.Stop();

            if (_idlePaused || GetIdleTimeout(MainFrame.Content) == null)
                return;

            ReturnToVisitorHome();
        }

        // Called by GameSelection right before a game launches
        public void PauseIdleTimer()
        {
            _idlePaused = true;
            _idleTimer.Stop();
        }

        // Called by GameSelection once the game and survey are done: a full countdown starts now
        public void ResumeIdleTimer()
        {
            _idlePaused = false;
            ResetIdleTimer();
        }

        private void ReturnToVisitorHome()
        {
            KeyboardHelper.CloseTouchKeyboard();

            // Home is the OLDEST entry in the navigation history. Remove every newer entry,
            // then go back once: the same result as pressing Back all the way, in one step.
            // Afterwards the history is empty, so the next visitor can't go "Back" into the
            // last visitor's or ranger's pages.
            while (MainFrame.BackStack != null && MainFrame.BackStack.Cast<object>().Count() > 1)
            {
                MainFrame.RemoveBackEntry();
            }

            if (MainFrame.CanGoBack)
            {
                MainFrame.GoBack();
            }
        }

        // ---------- Buttons ----------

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