using Capstone_UI.Models;
using Capstone_UI.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Capstone_UI
{
    public partial class AnalyticsDashboard : Page
    {
        private string _selectedPeriod = "Month";

        private DateTime _referenceDate = DateTime.Now;

        public AnalyticsDashboard()
        {
            InitializeComponent();

            // Keep database game metadata in sync before analytics queries run.
            GameSelection.SyncGamesWithDatabase();

            UpdatePeriodButtonStyles();
            LoadDashboard();
        }

        private void LoadDashboard()
        {
            DateTime startDate = GetPeriodStart();
            DateTime endDate = GetPeriodEnd();

            DashboardSummary summary =
                App.Db.GetDashboardSummary(
                    startDate,
                    endDate);

            TotalSessionsText.Text =
                summary.TotalSessions.ToString("N0");

            PopularGameText.Text =
                summary.MostPopularGame;

            AveragePlaytimeText.Text =
                summary.AveragePlaytimeDisplay;

            CompletionRateText.Text =
                summary.CompletionRateDisplay;
            int demographicTotal =
            summary.AdultSessions +
            summary.NonAdultSessions +
            summary.UnreportedSessions;

            DemographicTotalText.Text =
                demographicTotal.ToString("N0");

            AdultSessionsText.Text =
                FormatDemographic(summary.AdultSessions, demographicTotal);

            NonAdultSessionsText.Text =
                FormatDemographic(summary.NonAdultSessions, demographicTotal);

            UnreportedSessionsText.Text =
                FormatDemographic(summary.UnreportedSessions, demographicTotal);
            DrawDemographicsChart(
            summary.AdultSessions,
            summary.NonAdultSessions,
            summary.UnreportedSessions);

            ActivityChart.ItemsSource =
                App.Db.GetActivityData(
                    _selectedPeriod,
                    _referenceDate);

            PeriodLabel.Text =
                GetPeriodLabel();

            ActivitySubtitle.Text =
                GetActivitySubtitle();
        }

        private void PeriodButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button button)
            {
                return;
            }

            _selectedPeriod =
                button.Content?.ToString() ?? "Month";

            _referenceDate =
                DateTime.Now;

            UpdatePeriodButtonStyles();
            LoadDashboard();
        }
        private static string FormatDemographic(int count, int total)
        {
            double percentage = total == 0
                ? 0
                : (double)count / total;

            return $"{count:N0} ({percentage:P0})";
        }
        private void DrawDemographicsChart(
    int adults,
    int nonAdults,
    int unreported)
        {
            DemographicsChart.Children.Clear();

            const double center = 75;
            const double radius = 54;
            const double thickness = 22;

            int total = adults + nonAdults + unreported;

            // Background ring
            var backgroundRing = new Ellipse
            {
                Width = 130,
                Height = 130,
                Stroke = new SolidColorBrush(
                    Color.FromRgb(229, 229, 223)),
                StrokeThickness = thickness
            };

            Canvas.SetLeft(backgroundRing, 10);
            Canvas.SetTop(backgroundRing, 10);

            DemographicsChart.Children.Add(backgroundRing);

            // Leave the ring empty when there are no sessions.
            if (total == 0)
                return;

            int[] counts = { adults, nonAdults, unreported };

            Color[] colors =
            {
        Color.FromRgb(30, 86, 49),
        Color.FromRgb(148, 180, 122),
        Color.FromRgb(184, 188, 180)
    };

            double startAngle = -90;

            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] == 0)
                    continue;

                double sweepAngle =
                    (double)counts[i] / total * 360;

                var brush = new SolidColorBrush(colors[i]);

                // Handle a category representing 100%.
                if (counts[i] == total)
                {
                    var fullRing = new Ellipse
                    {
                        Width = 130,
                        Height = 130,
                        Stroke = brush,
                        StrokeThickness = thickness
                    };

                    Canvas.SetLeft(fullRing, 10);
                    Canvas.SetTop(fullRing, 10);

                    DemographicsChart.Children.Add(fullRing);
                    break;
                }

                double startRadians =
                    startAngle * Math.PI / 180;

                double endRadians =
                    (startAngle + sweepAngle) * Math.PI / 180;

                Point startPoint = new Point(
                    center + radius * Math.Cos(startRadians),
                    center + radius * Math.Sin(startRadians));

                Point endPoint = new Point(
                    center + radius * Math.Cos(endRadians),
                    center + radius * Math.Sin(endRadians));

                var figure = new PathFigure
                {
                    StartPoint = startPoint,
                    IsClosed = false
                };

                figure.Segments.Add(new ArcSegment
                {
                    Point = endPoint,
                    Size = new Size(radius, radius),
                    IsLargeArc = sweepAngle > 180,
                    SweepDirection = SweepDirection.Clockwise
                });

                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);

                var segment = new System.Windows.Shapes.Path
                {
                    Data = geometry,
                    Stroke = brush,
                    StrokeThickness = thickness
                };

                DemographicsChart.Children.Add(segment);

                startAngle += sweepAngle;
            }
        }
        private void PreviousPeriod_Click(
            object sender,
            RoutedEventArgs e)
        {
            _referenceDate =
                _selectedPeriod switch
                {
                    "Day" =>
                        _referenceDate.AddDays(-1),

                    "Week" =>
                        _referenceDate.AddDays(-7),

                    "Quarter" =>
                        _referenceDate.AddMonths(-3),

                    "Year" =>
                        _referenceDate.AddYears(-1),

                    _ =>
                        _referenceDate.AddMonths(-1)
                };

            LoadDashboard();
        }

        private void NextPeriod_Click(
            object sender,
            RoutedEventArgs e)
        {
            DateTime nextPeriod =
                _selectedPeriod switch
                {
                    "Day" =>
                        _referenceDate.AddDays(1),

                    "Week" =>
                        _referenceDate.AddDays(7),

                    "Quarter" =>
                        _referenceDate.AddMonths(3),

                    "Year" =>
                        _referenceDate.AddYears(1),

                    _ =>
                        _referenceDate.AddMonths(1)
                };

            if (nextPeriod > DateTime.Now)
            {
                return;
            }

            _referenceDate =
                nextPeriod;

            LoadDashboard();
        }

        private void GamePopularity_Click(
            object sender,
            RoutedEventArgs e)
        {
            NavigationService?.Navigate(
                new GamePopularityPage(
                    GetPeriodStart(),
                    GetPeriodEnd()));
        }

        private void EducationalCategories_Click(
            object sender,
            RoutedEventArgs e)
        {
            NavigationService?.Navigate(
                new EducationalCategoriesPage(
                    GetPeriodStart(),
                    GetPeriodEnd()));
        }

        private void UpdatePeriodButtonStyles()
        {
            List<Button> buttons =
                new List<Button>
                {
                    DayButton,
                    WeekButton,
                    MonthButton,
                    QuarterButton,
                    YearButton
                };

            foreach (Button button in buttons)
            {
                bool isSelected =
                    button.Content?.ToString() ==
                    _selectedPeriod;

                if (isSelected)
                {
                    button.Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30,
                                86,
                                49));

                    button.Foreground =
                        Brushes.White;
                }
                else
                {
                    button.Background =
                        Brushes.White;

                    button.Foreground =
                        Brushes.Black;
                }
            }
        }

        private DateTime GetPeriodStart()
        {
            if (_selectedPeriod == "Day")
            {
                return _referenceDate.Date;
            }

            if (_selectedPeriod == "Week")
            {
                int dayOffset =
                    ((int)_referenceDate.DayOfWeek + 6)
                    % 7;

                return _referenceDate
                    .Date
                    .AddDays(-dayOffset);
            }

            if (_selectedPeriod == "Quarter")
            {
                int quarterStartMonth =
                    ((_referenceDate.Month - 1) / 3)
                    * 3 + 1;

                return new DateTime(
                    _referenceDate.Year,
                    quarterStartMonth,
                    1);
            }

            if (_selectedPeriod == "Year")
            {
                return new DateTime(
                    _referenceDate.Year,
                    1,
                    1);
            }

            return new DateTime(
                _referenceDate.Year,
                _referenceDate.Month,
                1);
        }

        private DateTime GetPeriodEnd()
        {
            DateTime startDate =
                GetPeriodStart();

            return _selectedPeriod switch
            {
                "Day" =>
                    startDate.AddDays(1),

                "Week" =>
                    startDate.AddDays(7),

                "Quarter" =>
                    startDate.AddMonths(3),

                "Year" =>
                    startDate.AddYears(1),

                _ =>
                    startDate.AddMonths(1)
            };
        }

        private string GetPeriodLabel()
        {
            if (_selectedPeriod == "Day")
            {
                return _referenceDate
                    .ToString("MMMM d, yyyy");
            }

            if (_selectedPeriod == "Week")
            {
                DateTime startDate =
                    GetPeriodStart();

                DateTime endDate =
                    startDate.AddDays(6);

                return
                    $"{startDate:MMM d} - " +
                    $"{endDate:MMM d, yyyy}";
            }

            if (_selectedPeriod == "Quarter")
            {
                int quarter =
                    ((_referenceDate.Month - 1) / 3)
                    + 1;

                return
                    $"Q{quarter} " +
                    $"{_referenceDate.Year}";
            }

            if (_selectedPeriod == "Year")
            {
                return _referenceDate
                    .Year
                    .ToString();
            }

            return _referenceDate
                .ToString("MMMM yyyy");
        }

        private string GetActivitySubtitle()
        {
            return _selectedPeriod switch
            {
                "Day" =>
                    "Sessions by Hour",

                "Week" =>
                    "Sessions by Day",

                "Month" =>
                    "Sessions by Day",

                "Quarter" =>
                    "Sessions by Week",

                "Year" =>
                    "Sessions by Month",

                _ =>
                    "Sessions"
            };
        }
    }
}
