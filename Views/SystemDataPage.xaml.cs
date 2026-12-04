using Capstone_UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Capstone_UI
{
    public partial class SystemDataPage : Page
    {
        private readonly SystemDataService _systemDataService = new();
        private List<GameplayCsvRow> _currentPreviewRows = new();
        private DateTime _previewStartDate;
        private DateTime _previewEndDate;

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

        private void ViewCsvButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!TryGetSelectedDateRange(
                    out DateTime startDate,
                    out DateTime endDate))
            {
                return;
            }

            try
            {
                _currentPreviewRows =
                    _systemDataService.GetGameplayCsvRows(
                        startDate,
                        endDate.AddDays(1));

                _previewStartDate = startDate;
                _previewEndDate = endDate;

                CsvPreviewGrid.ItemsSource = _currentPreviewRows;

                CsvPreviewStatusText.Text =
                    $"{startDate:MMM d, yyyy} through {endDate:MMM d, yyyy} | " +
                    $"{_currentPreviewRows.Count} gameplay record(s)";

                DownloadCsvButton.IsEnabled =
                    _currentPreviewRows.Count > 0;

                MainSystemDataView.Visibility = Visibility.Collapsed;
                CsvPreviewView.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not load CSV data: {ex.Message}",
                    "CSV Preview Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void BackFromCsvPreviewButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            CsvPreviewView.Visibility = Visibility.Collapsed;
            MainSystemDataView.Visibility = Visibility.Visible;
        }

        private void DownloadCsvButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_currentPreviewRows.Count == 0)
            {
                MessageBox.Show(
                    "There are no gameplay records in the current CSV view to download.",
                    "Download CSV",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var saveDialog = new SaveFileDialog
            {
                Title = "Download Gameplay CSV",
                Filter = "CSV Files (*.csv)|*.csv",
                DefaultExt = ".csv",
                AddExtension = true,
                FileName =
                    $"CartersLake_Gameplay_{_previewStartDate:yyyyMMdd}_{_previewEndDate:yyyyMMdd}.csv"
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
                        _currentPreviewRows,
                        saveDialog.FileName);

                MessageBox.Show(
                    $"Download complete. {exportedRows} gameplay record(s) were written to:\n\n{saveDialog.FileName}",
                    "CSV Download Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not download CSV data: {ex.Message}",
                    "CSV Download Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private bool TryGetSelectedDateRange(
            out DateTime startDate,
            out DateTime endDate)
        {
            startDate = default;
            endDate = default;

            if (!StartDatePicker.SelectedDate.HasValue ||
                !EndDatePicker.SelectedDate.HasValue)
            {
                MessageBox.Show(
                    "Select both a start date and an end date.",
                    "View CSV",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return false;
            }

            startDate =
                StartDatePicker.SelectedDate.Value.Date;

            endDate =
                EndDatePicker.SelectedDate.Value.Date;

            if (endDate < startDate)
            {
                MessageBox.Show(
                    "The end date cannot be before the start date.",
                    "View CSV",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            return true;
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
