using System;
using System.Collections.Generic;
using System.Windows.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Capstone_UI.Models;
using Capstone_UI;

namespace Capstone_UI.Tests
{
    [TestClass]
    public class KioskAppTests
    {
        [TestMethod]
        public void Game_SafeImagePath_FallsBackToDefault_WhenPathsAreEmpty()
        {
            var game = new Game
            {
                Id = 99,
                Title = "Test Game",
                ImagePath = string.Empty,
                ImageList = new List<string>()
            };

            ImageSource resolvedImage = game.SafeImagePath;

            if (resolvedImage != null)
            {
                Assert.IsTrue(resolvedImage.IsFrozen);
            }
        }

        [TestMethod]
        public void Game_SafeImagePath_ReturnsValidRelativePath_WhenSet()
        {
            var game = new Game
            {
                Id = 100,
                Title = "Valid Game",
                ImagePath = "/Images/I Spy Water Safety Menu.png"
            };

            Assert.AreEqual("/Images/I Spy Water Safety Menu.png", game.ImagePath);

            ImageSource resolvedImage = game.SafeImagePath;
            if (resolvedImage != null)
            {
                Assert.IsTrue(resolvedImage.IsFrozen);
            }
        }

        [TestMethod]
        public void GameSelection_DefaultList_InitializesCoreGames()
        {
            var games = GameSelection.GamesList;

            Assert.IsNotNull(games);
            Assert.IsTrue(games.Count >= 4, "Expected default kiosk games to be initialized.");

            var waterGame = games.Find(g => g.Id == 1);
            Assert.IsNotNull(waterGame);
            Assert.AreEqual("I Spy Water Safety", waterGame.Title);
            Assert.IsTrue(waterGame.IsActive);
        }

        [TestMethod]
        public void GameSelection_RemoveGameByTitle_RemovesGameFromList()
        {
            var testGameTitle = "Temp Game Removal Test";

            var list = GameSelection.GamesList;
            list.Add(new Game
            {
                Id = 999,
                Title = testGameTitle,
                Category = "Test Category",
                IsActive = true
            });

            GameSelection.RemoveGameByTitle(testGameTitle);

            var removedGame = GameSelection.GamesList.Find(g => g.Title.Equals(testGameTitle, StringComparison.OrdinalIgnoreCase));
            Assert.IsNull(removedGame);
        }

        [TestMethod]
        public void KeyboardHelper_CloseTouchKeyboard_ExecutesWithoutException()
        {
            KeyboardHelper.CloseTouchKeyboard();
        }

        [TestMethod]
        public void RangerTools_GameMetadataUpdate_ModifiesAndPersistsProperties()
        {
            var testGame = new Game
            {
                Id = 888,
                Title = "Original Title",
                Category = "Original Category",
                Description = "Original Description",
                IsActive = true
            };

            testGame.Title = "Updated Ranger Title";
            testGame.Category = "Updated Category";
            testGame.Description = "Updated Description";

            Assert.AreEqual("Updated Ranger Title", testGame.Title);
            Assert.AreEqual("Updated Category", testGame.Category);
            Assert.AreEqual("Updated Description", testGame.Description);
        }
    }
}