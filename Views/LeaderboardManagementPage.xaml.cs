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
                .Where(game => game.HasScoreboard)
                .OrderBy(game => game.Title)
                .ToList();

            if (GameSelector.Items.Count == 0)
            {
                LeaderboardStatusText.Text =
                    "No installed games are marked as leaderboard-enabled.";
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
            VisibleEntries.Clear();
            HiddenEntries.Clear();

            if (GameSelector.SelectedItem is not Game selectedGame)
            {
                return;
            }

            try
            {
                var entries = App.Db.GetLeaderboard(
                    selectedGame.Id,
                    20);

                foreach (var entry in entries)
                {
                    VisibleEntries.Add(
                        new RangerLeaderboardEntry
                        {
                            Rank = entry.Rank,
                            Name = entry.Username,
                            DisplayValue = entry.Score?.ToString() ?? "No score",
                            Status = "Visible"
                        });
                }

                LeaderboardStatusText.Text =
                    entries.Count == 0
                        ? "No leaderboard entries exist for this game yet."
                        : $"{entries.Count} current leaderboard entr{(entries.Count == 1 ? "y" : "ies")}.";
            }
            catch
            {
                LeaderboardStatusText.Text =
                    "Leaderboard data could not be loaded from the current database.";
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

            VisibleEntries.Remove(entry);
            entry.Status = "Hidden this session";
            HiddenEntries.Add(entry);

            MessageBox.Show(
                "The entry is hidden in this Ranger screen for the current app session. Persistent hide/restore will use the revised database moderation service when it is merged.",
                "Leaderboard Management",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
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

            HiddenEntries.Remove(entry);
            entry.Status = "Visible";
            VisibleEntries.Add(entry);

            RecalculateVisibleRanks();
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
        public int Rank { get; set; }
        public string Name { get; set; } = "";
        public string DisplayValue { get; set; } = "";
        public string Status { get; set; } = "";
    }
}
