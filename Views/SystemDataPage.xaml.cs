using Capstone_UI.Services;
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Capstone_UI
{
    public partial class SystemDataPage : Page
    {
        private readonly SystemDataService _systemDataService = new();

        public SystemDataPage()
        {
            InitializeComponent();

            EndDatePicker.SelectedDate = DateTime.Today;
            StartDatePicker.SelectedDate = DateTime.Today.AddMonths(-1);

            try
            {
                _systemDataService.DeleteExpiredPersonalData(
                    DateTime.UtcNow.AddMonths(-2));
            }
            catch
            {
                // Retention cleanup should not prevent Rangers from opening the page.
            }
        }

        private void ExportCsvButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!StartDatePicker.SelectedDate.HasValue ||
                !EndDatePicker.SelectedDate.HasValue)
            {
                MessageBox.Show(
                    "Select both a start date and an end date.",
                    "Export Gameplay Data",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            DateTime startDate =
                StartDatePicker.SelectedDate.Value.Date;

            DateTime endDate =
                EndDatePicker.SelectedDate.Value.Date;

            if (endDate < startDate)
            {
                MessageBox.Show(
                    "The end date cannot be before the start date.",
                    "Export Gameplay Data",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var saveDialog = new SaveFileDialog
            {
                Title = "Export Gameplay Data",
                Filter = "CSV Files (*.csv)|*.csv",
                DefaultExt = ".csv",
                AddExtension = true,
                FileName =
                    $"CartersLake_Gameplay_{startDate:yyyyMMdd}_{endDate:yyyyMMdd}.csv"
            };

            try
            {
                DriveInfo? removableDrive =
                    DriveInfo.GetDrives().FirstOrDefault(
                        drive =>
                            drive.IsReady &&
                            drive.DriveType == DriveType.Removable);

                if (removableDrive != null)
                {
                    saveDialog.InitialDirectory =
                        removableDrive.RootDirectory.FullName;
                }
            }
            catch
            {
                // Fall back to the normal Windows save location.
            }

            if (saveDialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                int exportedRows =
                    _systemDataService.ExportGameplayCsv(
                        startDate,
                        endDate.AddDays(1),
                        saveDialog.FileName);

                MessageBox.Show(
                    $"Export complete. {exportedRows} gameplay record(s) were written to:\n\n{saveDialog.FileName}",
                    "Export Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not export gameplay data: {ex.Message}",
                    "Export Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void ClearPersonalDataButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            MessageBoxResult result = MessageBox.Show(
                "This permanently deletes stored visitor names.\n\nGameplay sessions, scores, outcomes, timestamps, and analytics are preserved.\n\nContinue?",
                "Confirm Personal Data Clearing",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int deleted =
                    _systemDataService.DeleteAllPersonalData();

                MessageBox.Show(
                    $"Personal data cleared. {deleted} visitor name record(s) were deleted.\n\nGameplay sessions and scores were preserved.",
                    "Personal Data Cleared",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not clear personal data: {ex.Message}",
                    "Data Clearing Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
