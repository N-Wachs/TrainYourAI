using System.Globalization;

namespace TrainYourAI.Simulation.Texts;

/// <summary>Turns game values into short texts.</summary>
public static class NumberTexts
{
    private static readonly string[] Suffixes = ["K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No"];

    /// <summary>
    /// Parameter count of a model: in full up to 99,999, then shortened (140.6K, 7.42M, 2B).
    /// Always rounded down, so a limit is never shown before it is reached.
    /// </summary>
    public static string Parameters(double parameters)
    {
        if (parameters < 100_000)
        {
            return Math.Floor(parameters).ToString("N0", CultureInfo.InvariantCulture);
        }

        double shortened = parameters;
        int suffixIndex = -1;
        while (shortened >= 1000 && suffixIndex < Suffixes.Length - 1)
        {
            shortened /= 1000;
            suffixIndex++;
        }

        if (shortened >= 1000)
        {
            return parameters.ToString("0.00e0", CultureInfo.InvariantCulture);
        }

        // decimal avoids 7.42 turning into 7.41 because of binary fractions
        int decimals = suffixIndex == 0 ? 1 : 2;
        decimal roundedDown = Math.Round((decimal)shortened, decimals, MidpointRounding.ToZero);
        return roundedDown.ToString(decimals == 1 ? "0.#" : "0.##", CultureInfo.InvariantCulture) + Suffixes[suffixIndex];
    }

    /// <summary>
    /// Memory and storage. One parameter needs 1 KB, so 1,000 parameters are 1 MB, 1M are 1 GB and 1B are 1 TB.
    /// Not realistic (it would be 2 bytes), but easy to calculate. All rules use parameters, only the texts use this.
    /// </summary>
    public static string Memory(double parameters)
    {
        string[] units = ["KB", "MB", "GB", "TB", "PB", "EB", "ZB", "YB"];
        double value = Math.Max(0, parameters);
        int unit = 0;
        // 999.5 would be shown as "1000"
        while (value >= 999.5 && unit < units.Length - 1)
        {
            value /= 1000;
            unit++;
        }

        string digits = value >= 99.95 ? "0" : value >= 9.995 ? "0.#" : "0.##";
        return value.ToString(digits, CultureInfo.InvariantCulture) + " " + units[unit];
    }

    /// <summary>In full up to 99,999 W, then "150 kW", "2.4 MW", so endless levels still fit.</summary>
    public static string Watts(double watts)
    {
        if (watts < 100_000)
        {
            return watts.ToString("N0", CultureInfo.InvariantCulture) + " W";
        }

        string[] units = ["W", "kW", "MW", "GW", "TW", "PW"];
        int unit = 0;
        while (watts >= 1000 && unit < units.Length - 1)
        {
            watts /= 1000;
            unit++;
        }

        return watts.ToString(watts >= 100 ? "0" : "0.#", CultureInfo.InvariantCulture) + " " + units[unit];
    }

    /// <summary>$12.50, $4,800, $2.41M</summary>
    public static string Money(double amount)
    {
        string sign = amount < 0 ? "-" : "";
        double value = Math.Abs(amount);
        return sign + "$" + value switch
        {
            < 1000 => value.ToString("0.00", CultureInfo.InvariantCulture),
            < 1_000_000 => Math.Floor(value).ToString("N0", CultureInfo.InvariantCulture),
            _ => Parameters(value),
        };
    }
}
