using Capstone_UI.Models;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Capstone_UI
{
    public partial class LeaderboardManagementPage : Page
    {
        public ObservableCollection<RangerLeaderboardEntry> VisibleEntries { get; } = new();
        public ObservableCollection<RangerLeaderboardEntry> HiddenEntries { get; } = new();

        public LeaderboardManagementPage()
        {
            InitializeComponent();

            VisibleEntriesGrid.ItemsSource = VisibleEntries;
            HiddenEntriesGrid.ItemsSource = HiddenEntries;

            LoadGames();
        }

        private void LoadGames()
        {
            GameSelector.ItemsSource = null;

            if (GameSelection.GamesList == null ||
                GameSelection.GamesList.Count == 0)
            {
                LeaderboardStatusText.Text = "No games are currently installed.";
                GameSelector.IsEnabled = false;
                return;
            }

            GameSelector.ItemsSource = GameSelection.GamesList
                .OrderBy(game => game.Title)
                .ToList();

            if (GameSelector.Items.Count == 0)
            {
                LeaderboardStatusText.Text =
                    "No installed games are available.";
                GameSelector.IsEnabled = false;
                return;
            }

            GameSelector.IsEnabled = true;
            GameSelector.SelectedIndex = 0;
        }

        private void GameSelector_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            LoadSelectedGameLeaderboard();
        }

        private void LoadSelectedGameLeaderboard()
        {
            VisibleEntries.Clear();
            HiddenEntries.Clear();

            if (GameSelector.SelectedItem is not Game selectedGame)
            {
                return;
            }

            try
            {
                var entries = App.Db.GetLeaderboardForManagement(
                    selectedGame.Id,
                    100);

                int visibleRank = 1;

                foreach (var entry in entries)
                {
                    var rangerEntry = new RangerLeaderboardEntry
                    {
                        GameDataId = entry.GameDataId,
                        Name = entry.Username,
                        DisplayValue = entry.Score.HasValue
                            ? entry.Score.Value.ToString("N0")
                            : selectedGame.HasScoreboard
                                ? "No score"
                                : "Good Job!",
                        Status = entry.IsHidden ? "Hidden" : "Visible"
                    };

                    if (entry.IsHidden)
                    {
                        HiddenEntries.Add(rangerEntry);
                    }
                    else
                    {
                        rangerEntry.Rank = visibleRank++;
                        VisibleEntries.Add(rangerEntry);
                    }
                }

                LeaderboardStatusText.Text =
                    entries.Count == 0
                        ? "No leaderboard entries exist for this game yet."
                        : $"{VisibleEntries.Count} visible, {HiddenEntries.Count} hidden.";
            }
            catch (System.Exception ex)
            {
                LeaderboardStatusText.Text =
                    "Leaderboard data could not be loaded from the current database.";
                System.Diagnostics.Debug.WriteLine($"Leaderboard management load error: {ex.Message}");
            }
        }

        private void HideSelectedButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (VisibleEntriesGrid.SelectedItem is not RangerLeaderboardEntry entry)
            {
                MessageBox.Show(
                    "Select a leaderboard entry first.",
                    "Leaderboard Management",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                App.Db.SetLeaderboardEntryHidden(entry.GameDataId, true);
                LoadSelectedGameLeaderboard();
            }
            catch (System.Exception ex)
            {
                MessageBox.Show(
                    $"Could not hide the leaderboard entry: {ex.Message}",
                    "Leaderboard Management",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void RestoreSelectedButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (HiddenEntriesGrid.SelectedItem is not RangerLeaderboardEntry entry)
            {
                MessageBox.Show(
                    "Select a hidden leaderboard entry first.",
                    "Leaderboard Management",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                App.Db.SetLeaderboardEntryHidden(entry.GameDataId, false);
                LoadSelectedGameLeaderboard();
            }
            catch (System.Exception ex)
            {
                MessageBox.Show(
                    $"Could not restore the leaderboard entry: {ex.Message}",
                    "Leaderboard Management",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void RecalculateVisibleRanks()
        {
            int rank = 1;

            foreach (var entry in VisibleEntries)
            {
                entry.Rank = rank;
                rank++;
            }

            VisibleEntriesGrid.Items.Refresh();
        }
    }

    public class RangerLeaderboardEntry
    {
        public int GameDataId { get; set; }
        public int Rank { get; set; }
        public string Name { get; set; } = "";
        public string DisplayValue { get; set; } = "";
        public string Status { get; set; } = "";
    }
}
