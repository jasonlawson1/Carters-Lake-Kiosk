using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text.Json.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Capstone_UI.Models
{
    public class Game : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        public int Id { get; set; }

        private string _title;
        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(nameof(Title)); }
        }

        private string _category;
        public string Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(nameof(Category)); }
        }

        private string _description;
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        public string ExecutablePath { get; set; }

        private string _metadataCsvPath;
        public string MetadataCsvPath
        {
            get => _metadataCsvPath;
            set { _metadataCsvPath = value; OnPropertyChanged(nameof(MetadataCsvPath)); }
        }

        private string _imagePath;
        public string ImagePath
        {
            get => _imagePath;
            set
            {
                if (_imagePath != value)
                {
                    _imagePath = value;
                    _cachedImagePath = null;
                    _cachedImageSource = null;

                    OnPropertyChanged(nameof(ImagePath));
                    OnPropertyChanged(nameof(SafeImagePath));
                }
            }
        }

        private List<string> _imageList = new List<string>();
        public List<string> ImageList
        {
            get => _imageList;
            set { _imageList = value; OnPropertyChanged(nameof(ImageList)); }
        }

        private bool _isActive = false;
        [JsonIgnore]   // not saved to installedGames.json; filled from the database (games.is_enabled) on load
        public bool IsActive
        {
            get => _isActive;
            set { _isActive = value; OnPropertyChanged(nameof(IsActive)); }
        }

        public bool HasScoreboard { get; set; }

        private string _gameStatus = "Healthy";
        [JsonIgnore]   // calculated from game_errors on load, not saved to JSON
        public string GameStatus
        {
            get => _gameStatus;
            set { _gameStatus = value; OnPropertyChanged(nameof(GameStatus)); }
        }

        private string _lastReportDate = "--";
        [JsonIgnore]   // calculated from game_errors on load, not saved to JSON
        public string LastReportDate
        {
            get => _lastReportDate;
            set { _lastReportDate = value; OnPropertyChanged(nameof(LastReportDate)); }
        }

        [JsonIgnore]
        private string _cachedImagePath;

        [JsonIgnore]
        private ImageSource _cachedImageSource;

        public void InvalidateImageCache()
        {
            _cachedImagePath = null;
            _cachedImageSource = null;
            OnPropertyChanged(nameof(ImagePath));
            OnPropertyChanged(nameof(ImageList));
            OnPropertyChanged(nameof(SafeImagePath));
        }

        [JsonIgnore]
        public ImageSource SafeImagePath
        {
            get
            {
                try
                {
                    string candidate = string.IsNullOrWhiteSpace(ImagePath)
                        ? "/Images/DefaultGameMenu.png"
                        : ImagePath.Trim();

                    string fullPath = ResolveExistingImagePath(candidate);

                    if (string.IsNullOrEmpty(fullPath))
                    {
                        fullPath = ResolveExistingImagePath("/Images/DefaultGameMenu.png");
                    }

                    if (string.IsNullOrEmpty(fullPath))
                    {
                        _cachedImagePath = null;
                        _cachedImageSource = null;
                        return null;
                    }

                    if (_cachedImagePath == fullPath && _cachedImageSource != null)
                    {
                        return _cachedImageSource;
                    }

                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    _cachedImagePath = fullPath;
                    _cachedImageSource = bitmap;
                    return _cachedImageSource;
                }
                catch
                {
                    return null;
                }
            }
        }

        private static string ResolveExistingImagePath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                return null;
            }

            string normalized = rawPath
                .TrimStart('/', '\\')
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);

            string directPath = Path.IsPathRooted(normalized)
                ? normalized
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, normalized);

            if (File.Exists(directPath))
            {
                return Path.GetFullPath(directPath);
            }

            string assetPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", normalized);
            if (File.Exists(assetPath))
            {
                return Path.GetFullPath(assetPath);
            }

            return null;
        }
    }
}