using System.Globalization;

namespace ModelGuard.Models;

/// <summary>Room facts independent of model objects.</summary>
public sealed record RoomFacts(long ElementId, string Number, string Name, string Level, bool Placed, double AreaM2, bool Redundant);
/// <summary>Problems in room delivery data.</summary>
public enum RoomProblemKind { NotPlaced, NotEnclosed, Redundant, NoNumber, NoName, DuplicateNumber }
/// <summary>A room problem and its next action.</summary>
public sealed record RoomProblem(long ElementId, RoomProblemKind Kind, string Description, string SuggestedAction);

/// <summary>Checks placement, enclosure and room identities.</summary>
public static class RoomCheck
{
    public static IReadOnlyList<RoomProblem> Check(IReadOnlyList<RoomFacts> rooms)
    {
        var counts = rooms.Select(r => r.Number?.Trim() ?? "").Where(n => n.Length > 0)
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var result = new List<RoomProblem>();
        foreach (var r in rooms)
        {
            string n = r.Number?.Trim() ?? "", name = r.Name?.Trim() ?? "";
            string number = n.Length == 0 ? "(no number)" : n;
            string level = string.IsNullOrEmpty(r.Level) ? "" : $" on {r.Level}";
            void Add(RoomProblemKind kind, string description, string action) => result.Add(new(r.ElementId, kind, description, action));
            if (!r.Placed)
                Add(RoomProblemKind.NotPlaced, $"Room {number} is not placed in the model.", "Place the room in a plan view, or delete it if it is no longer needed.");
            else
            {
                if (r.Redundant)
                    Add(RoomProblemKind.Redundant, $"Room {number}{level} is in the same enclosed area as another room.", "Delete one of the rooms or split the area with a room separation line.");
                else if (r.AreaM2 <= 1e-9)
                    Add(RoomProblemKind.NotEnclosed, $"Room {number}{level} is not enclosed, so it has no area.", "Close the boundary with walls or room separation lines.");
                if (n.Length == 0) Add(RoomProblemKind.NoNumber, $"Room{(name.Length > 0 ? " " + name : "")}{level} has no number.", "Give the room a number.");
                if (name.Length == 0) Add(RoomProblemKind.NoName, $"Room {number}{level} has no name.", "Give the room a name.");
            }
            if (n.Length > 0 && counts[n] > 1)
                Add(RoomProblemKind.DuplicateNumber, $"Number '{n}' is used by {counts[n].ToString(CultureInfo.InvariantCulture)} rooms.", "Give each room its own number.");
        }
        return result;
    }

    public static string Label(RoomProblemKind kind) => kind switch
    {
        RoomProblemKind.NotPlaced => "Not placed", RoomProblemKind.NotEnclosed => "Not enclosed",
        RoomProblemKind.Redundant => "Redundant", RoomProblemKind.NoNumber => "No number",
        RoomProblemKind.NoName => "No name", RoomProblemKind.DuplicateNumber => "Duplicate number",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
