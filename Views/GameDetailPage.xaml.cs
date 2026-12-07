using Capstone_UI.Models;
using Capstone_UI.Services;
using System.Windows;
using System.Windows.Controls;

namespace Capstone_UI
{
    public partial class GameDetailPage : Page
    {
        public GameDetailPage(
            int gameId,
            string gameName,
            System.DateTime startDate,
            System.DateTime endDate)
        {
            InitializeComponent();

            GameDetailSummary details =
                App.Db.GetGameDetails(
                    gameId,
                    gameName,
                    startDate,
                    endDate);

            GameNameText.Text =
                details.GameName;

            SessionsText.Text =
                details.TotalSessions.ToString("N0");

            AverageText.Text =
                details.AveragePlaytimeDisplay;

            CompletionText.Text =
                details.CompletionRateDisplay;

            BestScoreText.Text =
                details.BestScoreDisplay;

            OutcomeText.Text =
                $"Completed: {details.Completed}\n" +
                $"Abandoned: {details.Abandoned}\n" +
                $"Timeout: {details.Timeout}\n" +
                $"Abnormal Termination: {details.Crashed}\n" +
                $"Unknown Outcome: {details.Unknown}\n\n" +
                $"Game Health Incidents: {details.TechnicalIssues}";
        }
    }
}
