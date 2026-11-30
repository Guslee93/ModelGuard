using System.Text.RegularExpressions;

namespace ModelGuard.Models;

/// <summary>The fire resistance class letters, weakest first (EN 13501-2). REI counts as EI for a door.</summary>
public enum FireCriteria { E, EW, EI }

/// <summary>A parsed fire class, e.g. EI2 30-Sa → (EI, 30, "EI2 30-Sa").</summary>
/// <param name="Criteria">The class letters: E, EW or EI.</param>
/// <param name="Minutes">The resistance in minutes.</param>
/// <param name="Original">The text as it was written, so a finding can be traced back to the model.</param>
public sealed record FireClass(FireCriteria Criteria, int Minutes, string Original)
{
    /// <summary>The standard classification times in minutes.</summary>
    public static readonly IReadOnlyList<int> StandardMinutes = new[] { 15, 20, 30, 45, 60, 90, 120, 180, 240 };

    /// <summary>
    /// A fire class as people write it: the letters, the time in minutes and optional add-on classes. Add-ons with a
    /// dash can be any code ("-Sa", "-C5"); without a dash only the EN 13501-2 codes C/C0–C5, Sa, Sm, S200 and M are
    /// accepted, so free text such as "EI 30 min" is still not read as a class. The sub-class digit ("EI2 30") is
    /// part of the time here, so "EI230" is read as a sub-class 2 and 30 minutes.
    /// </summary>
    private static readonly Regex Pattern = new(
        @"^(?<crit>REI|EI|EW|E)(?<rest>\d{2,4})(?<suffix>(-[A-Z][A-Z0-9]*|C[0-5]?|SA|SM|S200|M)*)$", RegexOptions.Compiled);

    /// <summary>
    /// A sub-class digit written apart from the time ("EI1 20", "EI 2 30"). The space is the only thing that tells
    /// "EI1 20" (20 minutes) from "EI120" (120 minutes), so it is read before the spaces are removed.
    /// </summary>
    private static readonly Regex SpacedSubClass = new(@"^(REI|EI|EW|E) ?[12] \d", RegexOptions.Compiled);

    /// <summary>Reads a fire class as people type it, or null when it cannot be read with certainty.</summary>
    public static FireClass? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        // Any whitespace (also a non-breaking space or a tab from a pasted value) counts as one space.
        string spaced = Regex.Replace(text.Trim().ToUpperInvariant(), @"\s+", " ");
        bool subClassApart = SpacedSubClass.IsMatch(spaced);
        // Otherwise spaces are only a typing habit: "EI 30" and "EI30" are the same class.
        Match match = Pattern.Match(spaced.Replace(" ", ""));
        if (!match.Success)
            return null;
        int? minutes = MinutesFrom(match.Groups["rest"].Value, subClassApart);
        if (minutes == null)
            return null;
        FireCriteria criteria = match.Groups["crit"].Value switch
        {
            "REI" => FireCriteria.EI,   // REI adds load-bearing to EI; for a door it is read as EI.
            "EI" => FireCriteria.EI,
            "EW" => FireCriteria.EW,
            _ => FireCriteria.E
        };
        return new FireClass(criteria, minutes.Value, text);
    }

    /// <summary>The project format (decision Y6): letters and minutes with no space, e.g. "EI60".</summary>
    public string ProjectFormat => $"{Criteria}{Minutes}";

    /// <summary>
    /// The time in minutes. Read without a sub-class first, so "EI120" is 120 minutes and not a sub-class 1 with
    /// 20. Only when the whole number is not a standard time is the first digit read as a sub-class ("EI230" is 30).
    /// When the sub-class was written apart ("EI1 20"), the first digit is always the sub-class.
    /// </summary>
    private static int? MinutesFrom(string rest, bool subClassApart)
    {
        if (!subClassApart && int.TryParse(rest, out int whole) && StandardMinutes.Contains(whole))
            return whole;
        if (rest.Length > 1 && (rest[0] == '1' || rest[0] == '2') &&
            int.TryParse(rest.Substring(1), out int remainder) && StandardMinutes.Contains(remainder))
            return remainder;
        return null;
    }
}

/// <summary>The FR-02 comparison of a door and its host wall.</summary>
public enum DoorVersusWall { DoorMeetsWall, DoorBelowWall, NotComparable }

/// <summary>Compares a door's fire class with the fire class of the wall that hosts it.</summary>
public static class FireRatingComparison
{
    /// <summary>
    /// DoorBelowWall when the door's minutes are lower than the wall's, or its criteria are weaker (an E door in an
    /// EI wall). NotComparable when either value cannot be parsed. Otherwise DoorMeetsWall.
    /// </summary>
    public static DoorVersusWall Compare(string? doorRating, string? wallRating)
    {
        FireClass? door = FireClass.Parse(doorRating);
        FireClass? wall = FireClass.Parse(wallRating);
        if (door == null || wall == null)
            return DoorVersusWall.NotComparable;
        // The criteria are ordered weakest first, so E is below EW and EW is below EI.
        if (door.Minutes < wall.Minutes || door.Criteria < wall.Criteria)
            return DoorVersusWall.DoorBelowWall;
        return DoorVersusWall.DoorMeetsWall;
    }

    /// <summary>
    /// The finding text for a door below its wall, in the project format:
    /// "Door is EI30, its host wall is EI60: the door needs at least EI60."
    /// Use the parsed classes' ProjectFormat, never the raw text, for both values.
    /// </summary>
    public static string Explain(FireClass door, FireClass wall) =>
        $"Door is {door.ProjectFormat}, its host wall is {wall.ProjectFormat}: the door needs at least {wall.ProjectFormat}.";
}
