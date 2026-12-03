using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Capstone_UI.Services;

/// <summary>
/// Checks visitor names against a list of blocked words before they're saved or shown on the leaderboard.
/// The lists live in text files next to the .exe, so they can be edited without changing code:
///   BlockedWords.txt  - one word per line; lines starting with # are comments
///   AllowedNames.txt  - real names that would otherwise be caught (e.g. surnames)
/// </summary>
public class NameFilter
{
    // The filter the app uses, loaded from the two text files the first time it's needed
    public static NameFilter Default { get; } = FromFiles("BlockedWords.txt", "AllowedNames.txt");

    // Words this short (or shorter) only count as a whole word, so "Cassandra" or "Glass" isn't blocked
    private const int ShortWordLength = 3;

    private readonly HashSet<string> _blocked;
    private readonly HashSet<string> _allowed;

    public NameFilter(IEnumerable<string> blockedWords, IEnumerable<string>? allowedNames = null)
    {
        _blocked = blockedWords
            .Select(w => Normalize(w, keepSpaces: false))
            .Where(w => w.Length > 0)
            .ToHashSet();

        _allowed = (allowedNames ?? Enumerable.Empty<string>())
            .Select(w => Normalize(w, keepSpaces: false))
            .Where(w => w.Length > 0)
            .ToHashSet();
    }

    public static NameFilter FromFiles(string blockedFile, string allowedFile) =>
        new NameFilter(ReadList(blockedFile), ReadList(allowedFile));

    private static IEnumerable<string> ReadList(string fileName)
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
        if (!File.Exists(path))
        {
            System.Diagnostics.Debug.WriteLine($"NameFilter: {fileName} not found. No words will be filtered from it.");
            return Array.Empty<string>();
        }

        return File.ReadAllLines(path)
                   .Where(line => !line.TrimStart().StartsWith("#"));
    }

    /// <summary>True if the name is OK to save and display.</summary>
    public bool IsAllowed(string name)
    {
        // "B.a d" -> "bad": every letter joined together, so hidden words can't slip through
        string joined = Normalize(name, keepSpaces: false);

        // Take allowed names out first, so "Sam Dickson" isn't blocked for the word hidden inside "Dickson"
        foreach (string allowedName in _allowed)
            joined = joined.Replace(allowedName, "");

        if (joined.Length == 0)
            return true;

        // "Rat King" -> ["rat", "king"]: the separate words, for checking short blocked words
        string[] words = Normalize(name, keepSpaces: true)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !_allowed.Contains(w))
            .ToArray();

        foreach (string blocked in _blocked)
        {
            bool hit = blocked.Length <= ShortWordLength
                ? joined == blocked || words.Contains(blocked)   // short: the whole name, or a whole word in it
                : joined.Contains(blocked);                       // long: anywhere, even hidden inside

            if (hit)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Lowercases, turns common look-alike characters back into letters (0->o, 4->a, $->s ...),
    /// and removes everything that isn't a letter. With keepSpaces, removed characters become spaces
    /// so the separate words can still be found.
    /// </summary>
    private static string Normalize(string input, bool keepSpaces)
    {
        var sb = new StringBuilder(input.Length);

        foreach (char c in input.ToLowerInvariant())
        {
            char mapped = c switch
            {
                '0' => 'o',
                '1' or '!' or '|' => 'i',
                '3' => 'e',
                '4' or '@' => 'a',
                '5' or '$' => 's',
                '7' => 't',
                '8' => 'b',
                _ => c
            };

            if (char.IsLetter(mapped))
                sb.Append(mapped);
            else if (keepSpaces)
                sb.Append(' ');
        }

        return sb.ToString();
    }
}