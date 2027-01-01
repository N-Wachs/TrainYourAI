using System.Globalization;
using System.Text;

namespace TrainYourAI.Simulation.Online;

/// <summary>In the order in which they are shown. Every player of a lobby has another one.</summary>
public enum PlayerColor
{
    Blue,
    Green,
    Yellow,
    Purple,
}

/// <param name="Number">0 is always the host, guests have other numbers that are never used twice in a lobby.</param>
public sealed record OnlinePlayer(int Number, string Name, PlayerColor Color)
{
    public bool IsHost => Number == 0;
}

/// <summary>Limits for everything that players type in. The host checks them again, because a guest could send anything.</summary>
public static class OnlineRules
{
    public const int MostPlayers = 4;
    public const int ShortestName = 2;
    public const int LongestName = 16;
    public const int ShortestLobbyName = 3;
    public const int LongestLobbyName = 24;
    public const int ShortestPassword = 4;
    public const int LongestPassword = 32;
    public const int PasswordAttempts = 3;

    public static bool IsName(string name) => IsClean(name, ShortestName, LongestName);

    public static bool IsLobbyName(string name) => IsClean(name, ShortestLobbyName, LongestLobbyName);

    public static bool IsPassword(string password) => password.Length is >= ShortestPassword and <= LongestPassword;

    /// <summary>One line without invisible letters and without spaces at the ends. Nothing that could change the display of others.</summary>
    public static string Clean(string text, int longest)
    {
        var clean = new StringBuilder();
        foreach (Rune rune in text.EnumerateRunes())
        {
            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            bool isSpace = Rune.IsWhiteSpace(rune);
            if (isSpace && (clean.Length == 0 || clean[^1] == ' '))
            {
                continue;
            }

            bool isHidden = category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
                or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.EnclosingMark;
            string next = isSpace ? " " : rune.ToString();
            if (isHidden && !isSpace)
            {
                continue;
            }

            if (clean.Length + next.Length > longest)
            {
                break;
            }

            clean.Append(next);
        }

        return clean.ToString().Trim();
    }

    private static bool IsClean(string text, int shortest, int longest) =>
        text.Length >= shortest && text.Length <= longest && Clean(text, longest) == text;
}
