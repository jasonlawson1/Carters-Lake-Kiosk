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

namespace Capstone_UI
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void Play_Button_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new GameSelection());
        }

        private void MainFrame_Navigated(object sender, NavigationEventArgs e)
        {
            SolidColorBrush redBrush = (TryFindResource("ExitRed") as SolidColorBrush)
                ?? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A6192E"));

            if (e.Content is RangerTools)
            {
                // Ranger Tools should be exited through the explicit Ranger Logout action.
                FooterActionButton.Visibility = Visibility.Collapsed;
                RangerButton.Visibility = Visibility.Collapsed;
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

            RangerButton.Visibility = Visibility.Visible;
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
