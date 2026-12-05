using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Capstone_UI.Services
{
    public sealed class GameCsvMetadata
    {
        public string Title { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public List<string> SourceImagePaths { get; init; } = new();
        public string? SourceImagePath => SourceImagePaths.FirstOrDefault();
        public List<string> SavedImagePaths { get; set; } = new();
        public string? SavedImagePath
        {
            get => SavedImagePaths.FirstOrDefault();
            set
            {
                SavedImagePaths.Clear();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    SavedImagePaths.Add(value);
                }
            }
        }
    }

    public static class GameMetadataCsvService
    {
        private const int MaxImages = 4;
        private static readonly string[] SupportedImageExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".bmp" };

        public static GameCsvMetadata? ParseFirstEntry(string csvPath, string? fallbackTitle = null)
        {
            if (string.IsNullOrWhiteSpace(csvPath) || !File.Exists(csvPath))
                return null;

            string[] rawLines = File.ReadAllLines(csvPath, Encoding.UTF8);
            List<string> lines = rawLines
                .Select((line, idx) => idx == 0 ? line.TrimStart('\uFEFF') : line)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();

            if (lines.Count == 0)
                return null;

            char delimiter = DetectDelimiter(lines[0]);
            List<string> firstRowCells = ParseCsvLine(lines[0], delimiter);
            List<string> normalizedFirstRow = firstRowCells
                .Select(h => NormalizeHeader(h))
                .ToList();

            int titleIdx = FindColumnIndex(normalizedFirstRow, "title", "name", "gametitle");
            int descIdx = FindColumnIndex(normalizedFirstRow, "description", "desc", "summary");
            int catIdx = FindColumnIndex(normalizedFirstRow, "category", "genre", "type");

            List<int> imageColumnIndices = FindImageColumnIndices(normalizedFirstRow);
            int singleImageIdx = FindColumnIndex(
                normalizedFirstRow,
                "image", "imagepath", "imagefile", "thumbnail");

            bool hasRecognizedHeader = titleIdx >= 0
                || descIdx >= 0
                || catIdx >= 0
                || imageColumnIndices.Count > 0
                || singleImageIdx >= 0;

            string title;
            string description;
            string category;
            List<string> resolvedImages = new List<string>();

            if (hasRecognizedHeader)
            {
                if (lines.Count < 2)
                    return null;

                List<string> values = ParseCsvLine(lines[1], delimiter);

                title = GetValue(values, titleIdx);
                description = GetValue(values, descIdx);
                category = GetValue(values, catIdx);

                if (imageColumnIndices.Count > 0)
                {
                    foreach (int colIdx in imageColumnIndices)
                    {
                        if (resolvedImages.Count >= MaxImages)
                            break;

                        AddResolvedImage(csvPath, GetValue(values, colIdx), resolvedImages);
                    }
                }
                else if (singleImageIdx >= 0)
                {
                    string rawSingle = GetValue(values, singleImageIdx);
                    string[] parts = rawSingle.Split(new[] { ';', '|' }, StringSplitOptions.RemoveEmptyEntries);

                    foreach (string part in parts)
                    {
                        if (resolvedImages.Count >= MaxImages)
                            break;

                        AddResolvedImage(csvPath, part, resolvedImages);
                    }
                }
            }
            else
            {
                // Headerless format: Title, Category, Description, [optional Image1..Image4]
                title = GetValue(firstRowCells, 0);
                category = GetValue(firstRowCells, 1);
                description = GetValue(firstRowCells, 2);

                for (int col = 3; col < firstRowCells.Count && resolvedImages.Count < MaxImages; col++)
                {
                    AddResolvedImage(csvPath, firstRowCells[col], resolvedImages);
                }
            }

            // If no explicit image paths were given in the CSV, discover up to 4 images in the CSV folder
            if (resolvedImages.Count == 0)
            {
                DiscoverFolderImages(csvPath, resolvedImages);
            }

            if (string.IsNullOrWhiteSpace(title))
                title = fallbackTitle ?? Path.GetFileNameWithoutExtension(csvPath);

            return new GameCsvMetadata
            {
                Title = title.Trim(),
                Description = description.Trim(),
                Category = category.Trim(),
                SourceImagePaths = resolvedImages
            };
        }

        private static void DiscoverFolderImages(string csvPath, List<string> resolvedImages)
        {
            string? csvDir = Path.GetDirectoryName(csvPath);
            if (string.IsNullOrWhiteSpace(csvDir) || !Directory.Exists(csvDir))
                return;

            // Prefer a dedicated Thumbnails or Images subfolder if present, otherwise scan the CSV folder directly
            string[] candidateDirs =
            {
                Path.Combine(csvDir, "Thumbnails"),
                Path.Combine(csvDir, "Images"),
                csvDir
            };

            foreach (string dir in candidateDirs)
            {
                if (!Directory.Exists(dir))
                    continue;

                var found = Directory.EnumerateFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(f => SupportedImageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                    .Where(f => !Path.GetFileName(f).Equals("DefaultGameMenu.png", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .Take(MaxImages)
                    .ToList();

                if (found.Count > 0)
                {
                    foreach (string img in found)
                    {
                        if (!resolvedImages.Contains(img, StringComparer.OrdinalIgnoreCase))
                        {
                            resolvedImages.Add(img);
                        }
                    }
                    return;
                }
            }
        }

        public static List<string> SaveImagesToGameAssets(
            IEnumerable<string>? sourceImagePaths,
            string? destinationFolder = null)
        {
            var savedPaths = new List<string>();
            if (sourceImagePaths == null)
                return savedPaths;

            string targetDir = destinationFolder
                ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "GameImages");

            bool directoryCreated = false;

            foreach (string sourcePath in sourceImagePaths.Take(MaxImages))
            {
                if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                    continue;

                if (!directoryCreated)
                {
                    Directory.CreateDirectory(targetDir);
                    directoryCreated = true;
                }

                string ext = Path.GetExtension(sourcePath);
                string baseName = SanitizeFileName(Path.GetFileNameWithoutExtension(sourcePath));
                string uniqueName = $"{baseName}_{Guid.NewGuid():N}{ext}";
                string destPath = Path.Combine(targetDir, uniqueName);

                File.Copy(sourcePath, destPath, overwrite: true);
                savedPaths.Add(destPath);
            }

            return savedPaths;
        }

        private static char DetectDelimiter(string headerLine)
        {
            bool inQuotes = false;
            int commaCount = 0;
            int semicolonCount = 0;

            for (int i = 0; i < headerLine.Length; i++)
            {
                char c = headerLine[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < headerLine.Length && headerLine[i + 1] == '"')
                    {
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (!inQuotes)
                {
                    if (c == ',') commaCount++;
                    else if (c == ';') semicolonCount++;
                }
            }

            if (commaCount == 0 && semicolonCount > 0)
                return ';';

            return ',';
        }

        private static void AddResolvedImage(string csvPath, string rawImage, List<string> resolvedImages)
        {
            string? resolved = ResolveImagePath(csvPath, rawImage);
            if (!string.IsNullOrWhiteSpace(resolved) &&
                !resolvedImages.Contains(resolved, StringComparer.OrdinalIgnoreCase))
            {
                resolvedImages.Add(resolved);
            }
        }

        private static string? ResolveImagePath(string csvPath, string rawImage)
        {
            if (string.IsNullOrWhiteSpace(rawImage))
                return null;

            string cleaned = rawImage.Trim();

            if (Path.IsPathRooted(cleaned) && File.Exists(cleaned))
                return cleaned;

            string? csvDir = Path.GetDirectoryName(csvPath);
            if (!string.IsNullOrEmpty(csvDir))
            {
                string relativeToCsv = Path.GetFullPath(Path.Combine(csvDir, cleaned));
                if (File.Exists(relativeToCsv))
                    return relativeToCsv;
            }

            return null;
        }

        private static List<int> FindImageColumnIndices(List<string> headers)
        {
            string[] prefixes = { "image", "img", "thumbnail", "thumb" };
            var indices = new List<int>();

            for (int n = 1; n <= MaxImages; n++)
            {
                foreach (string prefix in prefixes)
                {
                    int idx = headers.IndexOf($"{prefix}{n}");
                    if (idx >= 0 && !indices.Contains(idx))
                    {
                        indices.Add(idx);
                        break;
                    }
                }
            }

            return indices;
        }

        private static string NormalizeHeader(string header)
        {
            var sb = new StringBuilder(header.Length);
            foreach (char ch in header.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch))
                    sb.Append(ch);
            }
            return sb.ToString();
        }

        private static int FindColumnIndex(List<string> headers, params string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                int idx = headers.IndexOf(candidate);
                if (idx >= 0)
                    return idx;
            }
            return -1;
        }

        private static string GetValue(List<string> values, int index)
        {
            if (index < 0 || index >= values.Count)
                return string.Empty;
            return values[index];
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? "game_image" : name;
        }

        private static List<string> ParseCsvLine(string line, char delimiter = ',')
        {
            var result = new List<string>();
            bool inQuotes = false;
            var current = new StringBuilder();

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == delimiter && !inQuotes)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }

            result.Add(current.ToString());
            return result;
        }
    }
}