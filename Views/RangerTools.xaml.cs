using Capstone_UI.Models;
using Capstone_UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Capstone_UI
{
    public partial class RangerTools : Page
    {
        public static string[] GameCategories { get; } =
        {
            "Corps Mission",
            "Cultural/Historical",
            "Environmental",
            "General Safety",
            "Project Tour",
            "Water Safety"
        };

        private readonly Dictionary<int, (string Title, string Category, string Description)> _manageGameSnapshot = new();

        public RangerTools()
        {
            InitializeComponent(); // Initialize the components of the RangerTools page. Keep on top
        }

        // Event handler for the back button click event. Navigates back to the previous page.
        private void rangerToolsBackButton_Click_1(object sender, RoutedEventArgs e)
        {
            if (this.NavigationService != null)
            {
                this.NavigationService.Content = null;
            }
        }

        // Logic for exit via the logo button. Opens the touch keyboard and requests application exit.
        private void logoExitRangerTools(object sender, RoutedEventArgs e)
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

        private void Page_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            try
            {
                DependencyObject clickedElement = e.OriginalSource as DependencyObject;
                bool clickedInsideTextBox = false;

                while (clickedElement != null)
                {
                    if (clickedElement is TextBox)
                    {
                        clickedInsideTextBox = true;
                        break;
                    }
                    if (clickedElement is Button ||
                        clickedElement is CheckBox ||
                        clickedElement is ComboBox ||
                        clickedElement is ComboBoxItem)
                    {
                        return;
                    }
                    clickedElement = VisualTreeHelper.GetParent(clickedElement);
                }

                if (!clickedInsideTextBox)
                {
                    FocusManager.SetFocusedElement(this, this);
                    Keyboard.ClearFocus();
                    KeyboardHelper.CloseTouchKeyboard();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Focus clear error: {ex.Message}");
            }
        }

        private void TextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                KeyboardHelper.OpenTouchKeyboard();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Keyboard open error: {ex.Message}");
            }
        }

        private void Thumbnail_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button button && button.DataContext is Game targetGame)
                {
                    string safeFolderName = string.Join("_", targetGame.Title.Split(Path.GetInvalidFileNameChars()));
                    string gameImagesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Games", safeFolderName, "Images");

                    Directory.CreateDirectory(gameImagesFolder);

                    // 1. Back up original state in case the user cancels
                    string oldPrimaryPath = targetGame.ImagePath;
                    var oldImageList = targetGame.ImageList != null ? new List<string>(targetGame.ImageList) : new List<string>();

                    MessageBox.Show("Select up to 4 new custom thumbnails in your desired order. Click 'Cancel' when finished.", "Reset Thumbnails", MessageBoxButton.OK, MessageBoxImage.Information);

                    List<string> stagedPaths = new List<string>();

                    // 2. Collect up to 4 images sequentially
                    for (int i = 1; i <= 4; i++)
                    {
                        OpenFileDialog imageDialog = new OpenFileDialog
                        {
                            Filter = "Image Files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|All Files (*.*)|*.*",
                            Title = $"Select Thumbnail {i} of 4 for '{targetGame.Title}' (Click Cancel to stop)",
                        };

                        if (imageDialog.ShowDialog() == true)
                        {
                            stagedPaths.Add(imageDialog.FileName);
                        }
                        else
                        {
                            break; // Stop collecting if cancelled
                        }
                    }

                    // 3. If user cancelled immediately, restore original state
                    if (stagedPaths.Count == 0)
                    {
                        targetGame.ImagePath = oldPrimaryPath;
                        targetGame.ImageList = oldImageList;
                        targetGame.InvalidateImageCache();
                        GamesDataGrid.Items.Refresh();

                        MessageBox.Show("Thumbnail edit cancelled. Existing images were kept.", "Cancelled", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    // 4. Wipe old files from disk to prevent bloat
                    try
                    {
                        foreach (string existingFile in Directory.GetFiles(gameImagesFolder))
                        {
                            File.Delete(existingFile);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Could not clear old images: {ex.Message}");
                    }

                    List<string> newImageList = new List<string>();

                    for (int i = 0; i < stagedPaths.Count; i++)
                    {
                        string sourcePath = stagedPaths[i];
                        string extension = Path.GetExtension(sourcePath);
                        string targetFileName = $"thumb_{i + 1}_{Guid.NewGuid():N}{extension}";
                        string destPath = Path.Combine(gameImagesFolder, targetFileName);

                        File.Copy(sourcePath, destPath, overwrite: true);

                        string relativePath = Path.Combine("Games", safeFolderName, "Images", targetFileName).Replace("\\", "/");
                        newImageList.Add("/" + relativePath);
                    }

                    // Set the new image list and primary display path on the game object
                    targetGame.ImageList = newImageList;
                    targetGame.ImagePath = newImageList[0];
                    targetGame.InvalidateImageCache();

                    // INSTANT AUTO-SAVE: Persist changes to disk immediately using current DataGrid items source
                    if (GamesDataGrid.ItemsSource is List<Game> currentList)
                    {
                        GameSelection.GamesList = currentList;
                    }
                    GameSelection.SaveGamesList();
                    GameSelection.RefreshActiveGamesList();

                    // Refresh the DataGrid to instantly render the new thumbnails on screen
                    GamesDataGrid.Items.Refresh();

                    MessageBox.Show($"Successfully reset, reordered, and saved thumbnails for '{targetGame.Title}'!", "Thumbnails Updated", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not update thumbnails: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Event handler for the "Add Game" button click event. Opens a file dialog to select a game executable and adds it to the kiosk system.
        private void AddGameButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                KeyboardHelper.OpenTouchKeyboard();

                string localGamesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Games");
                Directory.CreateDirectory(localGamesFolder);

                // Step 2: Select the game .exe
                OpenFileDialog openFileDialog = new OpenFileDialog
                {
                    Filter = "Game Executables (*.exe)|*.exe|All Files (*.*)|*.*",
                    Title = "Select Game Executable (USB or Local)",
                    InitialDirectory = localGamesFolder,
                    RestoreDirectory = true
                };

                if (openFileDialog.ShowDialog() == true)
                {
                    string sourceExePath = openFileDialog.FileName;

                    Application.Current.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                    var mainWindow = Window.GetWindow(this);
                    if (mainWindow != null)
                    {
                        mainWindow.Activate();
                        mainWindow.Focus();
                    }

                    if (GameSelection.GamesList == null)
                    {
                        GameSelection.GamesList = new List<Game>();
                    }

                    FileInfo newFileInfo = new FileInfo(sourceExePath);

                    bool isDuplicateGame = GameSelection.GamesList.Any(g =>
                    {
                        if (string.IsNullOrEmpty(g.ExecutablePath)) return false;

                        string existingFullPath = Path.IsPathRooted(g.ExecutablePath)
                            ? g.ExecutablePath
                            : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, g.ExecutablePath);

                        if (!File.Exists(existingFullPath)) return false;

                        FileInfo existingFileInfo = new FileInfo(existingFullPath);

                        return existingFileInfo.Name.Equals(newFileInfo.Name, StringComparison.OrdinalIgnoreCase) &&
                               existingFileInfo.Length == newFileInfo.Length;
                    });

                    if (isDuplicateGame)
                    {
                        MessageBox.Show("This game has already been added to the application.", "Duplicate Game", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    string defaultTitle = Path.GetFileNameWithoutExtension(sourceExePath);

                    // Step 3: Ask if the game comes with a CSV containing info
                    MessageBoxResult hasCsvResult = MessageBox.Show(
                        "Does this game come with a CSV file containing its title, description, category, and image?",
                        "Game CSV Info",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (hasCsvResult == MessageBoxResult.Yes)
                    {
                        AddGameFromCsv(sourceExePath, defaultTitle, mainWindow);
                        return;
                    }

                    // Otherwise keep the existing manual flow
                    AddGameManually(sourceExePath, defaultTitle, mainWindow);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not add game: {ex.Message}", "Error Adding Game", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }
        }

        private void AddGameFromCsv(string sourceExePath, string defaultTitle, Window? mainWindow)
        {
            string? exeDirectory = Path.GetDirectoryName(sourceExePath);

            // Step 4: Let the user select the CSV right next to the .exe
            OpenFileDialog csvDialog = new OpenFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*",
                Title = "Select Game Info CSV",
                InitialDirectory = !string.IsNullOrEmpty(exeDirectory) && Directory.Exists(exeDirectory)
                    ? exeDirectory
                    : AppDomain.CurrentDomain.BaseDirectory,
                RestoreDirectory = true
            };

            if (csvDialog.ShowDialog() != true)
            {
                return;
            }

            Application.Current.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            mainWindow?.Activate();
            mainWindow?.Focus();

            GameCsvMetadata? csvData = GameMetadataCsvService.ParseFirstEntry(csvDialog.FileName, defaultTitle);
            if (csvData == null)
            {
                MessageBox.Show(
                    "Could not read game details from the selected CSV file.",
                    "CSV Read Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            string customTitle = string.IsNullOrWhiteSpace(csvData.Title) ? defaultTitle : csvData.Title.Trim();

            if (GameSelection.GamesList.Any(g => g.Title.Equals(customTitle, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("There is a game with this title already in the list.", "Duplicate Title", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int? existingGameId = App.Db.GetGameIdByName(customTitle);
            if (existingGameId.HasValue)
            {
                MessageBoxResult reuseResult = MessageBox.Show(
                    $"A previously removed game named '{customTitle}' already exists in the database.\n\n" +
                    "Is this the same game?\n\n" +
                    "Selecting Yes will reconnect this installation to the existing gameplay and analytics history. " +
                    "Selecting No will cancel the add so you can use a different title.",
                    "Previously Installed Game",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (reuseResult != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            string? customCategory = PromptForCategory(csvData.Category);
            if (customCategory == null)
            {
                return;
            }
            string customDescription = string.IsNullOrWhiteSpace(csvData.Description)
                ? "Custom added game build."
                : csvData.Description.Trim();

            bool hasScoreboard = MessageBox.Show(
                "Does this game report scores?",
                "Game Scoreboard",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;

            string safeFolderName = string.Join("_", customTitle.Split(Path.GetInvalidFileNameChars()));
            string finalStoredPath = CopyOrLinkExecutable(sourceExePath, safeFolderName);
            string targetDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Games", safeFolderName);
            string imageTargetDirectory = Path.Combine(targetDirectory, "Images");

            Directory.CreateDirectory(targetDirectory);

            string? savedRelativeCsvPath = null;
            try
            {
                string csvFileName = Path.GetFileName(csvDialog.FileName);
                string destCsvPath = Path.Combine(targetDirectory, csvFileName);
                File.Copy(csvDialog.FileName, destCsvPath, overwrite: true);
                savedRelativeCsvPath = Path.Combine("Games", safeFolderName, csvFileName).Replace("\\", "/");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Could not copy CSV file '{csvDialog.FileName}': {ex.Message}");
            }

            List<string> gameImages = new List<string>();

            string normalizedSourceExeDir = !string.IsNullOrWhiteSpace(exeDirectory)
                ? Path.GetFullPath(exeDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.PathSeparator
                : string.Empty;

            foreach (string sourceImgPath in csvData.SourceImagePaths.Take(4))
            {
                if (string.IsNullOrWhiteSpace(sourceImgPath) || !File.Exists(sourceImgPath))
                    continue;

                try
                {
                    string fullImgPath = Path.GetFullPath(sourceImgPath);
                    string imgFileName = Path.GetFileName(fullImgPath);

                    bool alreadyInExeDir = !string.IsNullOrEmpty(normalizedSourceExeDir) &&
                        fullImgPath.StartsWith(normalizedSourceExeDir, StringComparison.OrdinalIgnoreCase);

                    string relativeImgPath;
                    if (alreadyInExeDir)
                    {
                        string subRelPath = fullImgPath.Substring(normalizedSourceExeDir.Length).Replace("\\", "/");
                        relativeImgPath = $"Games/{safeFolderName}/{subRelPath}";
                    }
                    else
                    {
                        Directory.CreateDirectory(imageTargetDirectory);
                        string destImgPath = Path.Combine(imageTargetDirectory, imgFileName);
                        File.Copy(fullImgPath, destImgPath, overwrite: true);
                        relativeImgPath = $"Games/{safeFolderName}/Images/{imgFileName}";
                    }

                    string normalizedPath = "/" + relativeImgPath;

                    if (!gameImages.Contains(normalizedPath, StringComparer.OrdinalIgnoreCase))
                    {
                        gameImages.Add(normalizedPath);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Could not process CSV image '{sourceImgPath}': {ex.Message}");
                }
            }

            if (gameImages.Count == 0)
            {
                gameImages.Add("/Images/DefaultGameMenu.png");
            }

            // Step 5: Save CSV content and images to gamelist
            SaveNewGameRecord(
                customTitle,
                finalStoredPath,
                customCategory,
                customDescription,
                gameImages,
                hasScoreboard,
                existingGameId,
                savedRelativeCsvPath);

            MessageBox.Show(
                $"'{customTitle}' was added from CSV with {gameImages.Count} image(s) and saved to the game list!",
                "Success",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void AddGameManually(string sourceExePath, string defaultTitle, Window? mainWindow)
        {
            string customTitle = KeyboardHelper.PromptWithKeyboard(
                "Enter the display title for this game:",
                "Game Title",
                defaultTitle);

            if (string.IsNullOrWhiteSpace(customTitle)) return;
            customTitle = customTitle.Trim();

            if (GameSelection.GamesList.Any(g => g.Title.Equals(customTitle, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("There is a game with this title already in the list.", "Duplicate Title", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int? existingGameId = App.Db.GetGameIdByName(customTitle);

            if (existingGameId.HasValue)
            {
                MessageBoxResult reuseResult = MessageBox.Show(
                    $"A previously removed game named '{customTitle}' already exists in the database.\n\n" +
                    "Is this the same game?\n\n" +
                    "Selecting Yes will reconnect this installation to the existing gameplay and analytics history. " +
                    "Selecting No will cancel the add so you can use a different title.",
                    "Previously Installed Game",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (reuseResult != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            string? customCategory = PromptForCategory("General Safety");
            if (customCategory == null)
            {
                return;
            }

            string customDescription = KeyboardHelper.PromptWithKeyboard(
                "Enter a short description for the game:",
                "Game Description",
                "Custom added game build for the kiosk.");

            if (string.IsNullOrWhiteSpace(customDescription)) customDescription = "Custom added game build.";

            bool hasScoreboard = MessageBox.Show(
                "Does this game report scores?",
                "Game Scoreboard",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;

            string safeFolderName = string.Join("_", customTitle.Split(Path.GetInvalidFileNameChars()));
            string finalStoredPath = CopyOrLinkExecutable(sourceExePath, safeFolderName);
            string targetDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Games", safeFolderName);
            string imageTargetDirectory = Path.Combine(targetDirectory, "Images");

            List<string> customImageList = new List<string>();

            MessageBox.Show("You can now select up to 4 custom screenshots/thumbnails for this game. Click 'Cancel' at any time to finish selecting.", "Custom Thumbnails", MessageBoxButton.OK, MessageBoxImage.Information);

            for (int i = 1; i <= 4; i++)
            {
                OpenFileDialog imageDialog = new OpenFileDialog
                {
                    Filter = "Image Files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|All Files (*.*)|*.*",
                    Title = $"Select Thumbnail {i} of 4 (Optional - Click Cancel to stop)"
                };

                if (imageDialog.ShowDialog() == true)
                {
                    Application.Current.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                    if (mainWindow != null)
                    {
                        mainWindow.Activate();
                        mainWindow.Focus();
                    }

                    try
                    {
                        Directory.CreateDirectory(imageTargetDirectory);
                        string sourceImgPath = imageDialog.FileName;
                        string imgFileName = Path.GetFileName(sourceImgPath);
                        string destImgPath = Path.Combine(imageTargetDirectory, imgFileName);

                        File.Copy(sourceImgPath, destImgPath, overwrite: true);

                        string relativeImgPath = Path.Combine("Games", safeFolderName, "Images", imgFileName).Replace("\\", "/");
                        customImageList.Add("/" + relativeImgPath);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Could not copy thumbnail {i}: {ex.Message}", "Image Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                else
                {
                    break;
                }
            }

            if (customImageList.Count == 0)
            {
                customImageList.Add("/Images/DefaultGameMenu.png");
            }

            SaveNewGameRecord(
                customTitle,
                finalStoredPath,
                customCategory.Trim(),
                customDescription.Trim(),
                customImageList,
                hasScoreboard,
                existingGameId);

            MessageBox.Show($"'{customTitle}' was successfully added with {customImageList.Count} thumbnail(s) and saved permanently!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static string CopyOrLinkExecutable(string sourceExePath, string safeFolderName)
        {
            string baseAppDirectory = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.PathSeparator;
            string? sourceDirectory = Path.GetDirectoryName(sourceExePath);
            string targetDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Games", safeFolderName);

            if (!sourceExePath.StartsWith(baseAppDirectory, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(sourceDirectory) && Directory.Exists(sourceDirectory))
                {
                    CopyDirectory(sourceDirectory, targetDirectory);
                }

                string exeFileName = Path.GetFileName(sourceExePath);
                return Path.Combine("Games", safeFolderName, exeFileName);
            }

            return sourceExePath.Substring(baseAppDirectory.Length);
        }

        private static void SaveNewGameRecord(
            string title,
            string executablePath,
            string category,
            string description,
            List<string> images,
            bool hasScoreboard,
            int? existingGameId,
            string? metadataCsvPath = null)
        {
            Game newGame = new Game
            {
                Id = GameSelection.GamesList.Count == 0 ? 1 : GameSelection.GamesList.Max(g => g.Id) + 1,
                Title = title,
                ExecutablePath = executablePath,
                Category = category,
                Description = description,
                ImagePath = images[0],
                ImageList = images,
                IsActive = false,
                HasScoreboard = hasScoreboard,
                GameStatus = "Healthy",
                LastReportDate = "--",
                MetadataCsvPath = metadataCsvPath
            };

            if (existingGameId.HasValue)
            {
                newGame.Id = existingGameId.Value;
                App.Db.EnsureGame(
                    newGame.Id,
                    newGame.Title,
                    newGame.Category);
            }
            else
            {
                newGame.Id = App.Db.InsertGame(
                    newGame.Title,
                    newGame.Category);
            }

            App.Db.SetGameEnabled(newGame.Id, false);
            GameSelection.GamesList.Add(newGame);
            GameSelection.SaveGamesList();
            GameSelection.RefreshActiveGamesList();
        }

        private void EditLeaderboardButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            NavigationService?.Navigate(
                new LeaderboardManagementPage());
        }

        private void AnalyticsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            NavigationService?.Navigate(
                new AnalyticsDashboard());
        }

        private void CloseAnalyticsPanel_Click(
            object sender,
            RoutedEventArgs e)
        {
            PanelMenuButtons.Visibility = Visibility.Visible;
        }

        private void SystemDataButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            NavigationService?.Navigate(
                new SystemDataPage());
        }

        private void RangerLogoutButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (NavigationService?.CanGoBack == true)
            {
                NavigationService.GoBack();
            }
        }

        private static void CopyDirectory(string sourceDir, string targetDir)
        {
            Directory.CreateDirectory(targetDir);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string targetFilePath = Path.Combine(targetDir, Path.GetFileName(file));
                File.Copy(file, targetFilePath, overwrite: true);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string targetSubDir = Path.Combine(targetDir, Path.GetFileName(subDir));
                CopyDirectory(subDir, targetSubDir);
            }
        }

        private void ManageGameListButton_Click(object sender, RoutedEventArgs e)
        {
            PanelMenuButtons.Visibility = Visibility.Collapsed;
            PanelManageGames.Visibility = Visibility.Visible;

            GameSelection.SyncGamesWithDatabase();

            if (GameSelection.GamesList != null)
            {
                foreach (var game in GameSelection.GamesList)
                {
                    string? normalizedCategory = GameCategories.FirstOrDefault(category =>
                        category.Equals(game.Category?.Trim(), StringComparison.OrdinalIgnoreCase));

                    if (normalizedCategory != null)
                    {
                        game.Category = normalizedCategory;
                    }

                    game.InvalidateImageCache();
                }

                _manageGameSnapshot.Clear();
                foreach (var game in GameSelection.GamesList)
                {
                    _manageGameSnapshot[game.Id] = (
                        game.Title ?? string.Empty,
                        game.Category ?? string.Empty,
                        game.Description ?? string.Empty);
                }
            }

            GamesDataGrid.ItemsSource = null;
            GamesDataGrid.ItemsSource = GameSelection.GamesList;
        }

        private void GameCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ComboBox comboBox &&
                comboBox.DataContext is Game game &&
                comboBox.SelectedItem is string selectedCategory)
            {
                game.Category = selectedCategory;
            }
        }

        private void EditDescriptionButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button button && button.DataContext is Game targetGame)
                {
                    KeyboardHelper.OpenTouchKeyboard();

                    string updatedDescription = KeyboardHelper.PromptWithKeyboard(
                        $"Edit description for '{targetGame.Title}':",
                        "Edit Description",
                        targetGame.Description);

                    if (updatedDescription != null)
                    {
                        targetGame.Description = updatedDescription.Trim();
                        GamesDataGrid.Items.Refresh();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not edit description: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }
        }

        private void ChkIsActive_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is FrameworkElement { DataContext: Game game })
                {
                    App.Db.SetGameEnabled(game.Id, game.IsActive);
                }

                if (GamesDataGrid.ItemsSource is List<Game> currentList)
                {
                    GameSelection.GamesList = currentList;
                }
                GameSelection.SaveGamesList();
                GameSelection.RefreshActiveGamesList();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Visibility save error: {ex.Message}");
            }
        }

        private void CloseManagePanel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                foreach (var game in GameSelection.GamesList)
                {
                    if (_manageGameSnapshot.TryGetValue(game.Id, out var original))
                    {
                        game.Title = original.Title;
                        game.Category = original.Category;
                        game.Description = original.Description;
                    }
                }

                GamesDataGrid.Items.Refresh();
                _manageGameSnapshot.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not discard unsaved changes: {ex.Message}",
                    "Close Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            PanelManageGames.Visibility = Visibility.Collapsed;
            PanelMenuButtons.Visibility = Visibility.Visible;
        }

        private void BtnSaveChanges_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (GamesDataGrid.ItemsSource is List<Game>)
                {
                    PersistManagedGames();
                    GameSelection.RefreshActiveGamesList();
                    _manageGameSnapshot.Clear();

                    MessageBox.Show("All game configurations and visibility settings were saved successfully.", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving changes: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }

            PanelManageGames.Visibility = Visibility.Collapsed;
            PanelMenuButtons.Visibility = Visibility.Visible;
        }

        private void PersistManagedGames()
        {
            if (GamesDataGrid.ItemsSource is List<Game> currentList)
            {
                GameSelection.GamesList = currentList;
            }

            foreach (Game game in GameSelection.GamesList)
            {
                if (string.IsNullOrWhiteSpace(game.Title))
                {
                    continue;
                }

                game.Title = game.Title.Trim();

                string? normalizedCategory = GameCategories.FirstOrDefault(category =>
                    category.Equals(game.Category?.Trim(), StringComparison.OrdinalIgnoreCase));

                if (normalizedCategory != null)
                {
                    game.Category = normalizedCategory;
                }

                App.Db.EnsureGame(game.Id, game.Title, game.Category);
            }

            GameSelection.SaveGamesList();
            GameSelection.SyncGamesWithDatabase();
            GamesDataGrid.Items.Refresh();
        }

        private static string? PromptForCategory(string? currentCategory)
        {
            var categoryBox = new ComboBox
            {
                ItemsSource = GameCategories,
                FontSize = 18,
                MinWidth = 360,
                MinHeight = 54,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 12, 0, 20)
            };

            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 48.0));
            itemStyle.Setters.Add(new Setter(Control.FontSizeProperty, 18.0));
            itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 8, 12, 8)));
            categoryBox.ItemContainerStyle = itemStyle;

            categoryBox.SelectedItem =
                GameCategories.FirstOrDefault(category =>
                    category.Equals(currentCategory?.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? "General Safety";

            var okButton = new Button
            {
                Content = "Use Category",
                MinWidth = 160,
                Height = 52,
                FontSize = 16,
                Margin = new Thickness(10, 0, 0, 0),
                IsDefault = true
            };

            var cancelButton = new Button
            {
                Content = "Cancel",
                MinWidth = 120,
                Height = 52,
                FontSize = 16,
                IsCancel = true
            };

            var buttonRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            buttonRow.Children.Add(cancelButton);
            buttonRow.Children.Add(okButton);

            var content = new StackPanel { Margin = new Thickness(24) };
            content.Children.Add(new TextBlock
            {
                Text = "Select an educational category:",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold
            });
            content.Children.Add(categoryBox);
            content.Children.Add(buttonRow);

            var dialog = new Window
            {
                Title = "Game Category",
                Content = content,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Application.Current?.MainWindow
            };

            okButton.Click += (_, _) => dialog.DialogResult = true;

            return dialog.ShowDialog() == true
                ? categoryBox.SelectedItem as string
                : null;
        }

        private void RemoveGameButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (GameSelection.GamesList == null || GameSelection.GamesList.Count == 0)
                {
                    MessageBox.Show("No games available to remove.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                KeyboardHelper.OpenTouchKeyboard();

                string currentGames = string.Join("\n", GameSelection.GamesList.Select(g => g.Title));

                string inputTitle = KeyboardHelper.PromptWithKeyboard(
                    $"Current games:\n{currentGames}\n\nEnter the exact title of the game to remove:",
                    "Remove Game",
                    string.Empty);

                if (string.IsNullOrWhiteSpace(inputTitle))
                    return;

                Game? targetGame = GameSelection.GamesList.FirstOrDefault(g =>
                    g.Title.Equals(inputTitle.Trim(), StringComparison.OrdinalIgnoreCase));

                if (targetGame == null)
                {
                    MessageBox.Show($"No game found matching '{inputTitle.Trim()}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(targetGame.MetadataCsvPath))
                {
                    try
                    {
                        string fullCsvPath = Path.IsPathRooted(targetGame.MetadataCsvPath)
                            ? targetGame.MetadataCsvPath
                            : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, targetGame.MetadataCsvPath);

                        if (File.Exists(fullCsvPath))
                        {
                            File.Delete(fullCsvPath);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Could not delete CSV '{targetGame.MetadataCsvPath}': {ex.Message}");
                    }
                }

                App.Db.SetGameEnabled(targetGame.Id, false);
                GameSelection.GamesList.Remove(targetGame);

                DeleteGameLocalFolder(targetGame, GameSelection.GamesList);

                GameSelection.SaveGamesList();
                GameSelection.RefreshActiveGamesList();

                if (GamesDataGrid.ItemsSource != null)
                {
                    GamesDataGrid.ItemsSource = null;
                    GamesDataGrid.ItemsSource = GameSelection.GamesList;
                }

                MessageBox.Show($"'{targetGame.Title}' and its local files were removed.", "Game Removed", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not remove game: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                KeyboardHelper.CloseTouchKeyboard();
            }
        }

        private static void DeleteGameLocalFolder(Game removedGame, IEnumerable<Game> remainingGames)
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string gamesRoot = Path.GetFullPath(Path.Combine(baseDir, "Games"))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                string? candidateFolder = TryGetGameSubfolder(removedGame, baseDir, gamesRoot);
                if (string.IsNullOrWhiteSpace(candidateFolder))
                    return;

                string fullCandidateFolder = Path.GetFullPath(candidateFolder)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                string? parentDir = Path.GetDirectoryName(fullCandidateFolder);
                if (string.IsNullOrWhiteSpace(parentDir) ||
                    !string.Equals(parentDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), gamesRoot, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fullCandidateFolder, gamesRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                bool stillReferenced = remainingGames.Any(g =>
                {
                    string? otherFolder = TryGetGameSubfolder(g, baseDir, gamesRoot);
                    if (string.IsNullOrWhiteSpace(otherFolder))
                        return false;

                    string fullOther = Path.GetFullPath(otherFolder)
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                    return string.Equals(fullOther, fullCandidateFolder, StringComparison.OrdinalIgnoreCase);
                });

                if (stillReferenced)
                    return;

                if (Directory.Exists(fullCandidateFolder))
                {
                    Directory.Delete(fullCandidateFolder, recursive: true);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Could not delete local game folder for '{removedGame.Title}': {ex.Message}");
            }
        }

        private static string? TryGetGameSubfolder(Game game, string baseDir, string gamesRoot)
        {
            string gamesRootWithSep = gamesRoot + Path.DirectorySeparatorChar;

            string?[] pathsToInspect =
            {
                game.ExecutablePath,
                game.MetadataCsvPath,
                game.ImageList?.FirstOrDefault()
            };

            foreach (string? rawPath in pathsToInspect)
            {
                if (string.IsNullOrWhiteSpace(rawPath))
                    continue;

                string trimmed = rawPath.TrimStart('/', '\\');
                string combined = Path.IsPathRooted(trimmed)
                    ? trimmed
                    : Path.Combine(baseDir, trimmed);

                string fullPath = Path.GetFullPath(combined);
                if (fullPath.StartsWith(gamesRootWithSep, StringComparison.OrdinalIgnoreCase))
                {
                    string remainder = fullPath.Substring(gamesRootWithSep.Length);
                    string? folderName = remainder.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(folderName))
                    {
                        return Path.Combine(gamesRoot, folderName);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(game.Title))
            {
                string safeFolderName = string.Join("_", game.Title.Split(Path.GetInvalidFileNameChars()));
                if (!string.IsNullOrWhiteSpace(safeFolderName))
                {
                    return Path.Combine(gamesRoot, safeFolderName);
                }
            }

            return null;
        }
    }
}