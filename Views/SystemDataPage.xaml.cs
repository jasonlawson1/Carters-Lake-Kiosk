using System;
using System.Windows;
using System.Windows.Controls;

namespace Capstone_UI
{
    public partial class SystemDataPage : Page
    {
        public SystemDataPage()
        {
            InitializeComponent();

            EndDatePicker.SelectedDate = DateTime.Today;
            StartDatePicker.SelectedDate = DateTime.Today.AddMonths(-1);
        }

        private void ClearPersonalDataButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            MessageBoxResult result = MessageBox.Show(
                "This action will remove identifying visitor information while preserving gameplay session analytics. Continue?",
                "Confirm Personal Data Clearing",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            MessageBox.Show(
                "The confirmation workflow is ready. The actual deletion action will be connected to the revised privacy cleanup service when it is merged.",
                "Backend Integration Pending",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
