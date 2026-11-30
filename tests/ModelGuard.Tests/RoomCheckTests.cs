using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class RoomCheckTests
{
    [Theory]
    [InlineData(RoomProblemKind.NotPlaced, "Not placed", "Room (no number) is not placed in the model.", "Place the room in a plan view, or delete it if it is no longer needed.")]
    [InlineData(RoomProblemKind.NotEnclosed, "Not enclosed", "Room (no number) on L1 is not enclosed, so it has no area.", "Close the boundary with walls or room separation lines.")]
    [InlineData(RoomProblemKind.Redundant, "Redundant", "Room (no number) on L1 is in the same enclosed area as another room.", "Delete one of the rooms or split the area with a room separation line.")]
    [InlineData(RoomProblemKind.NoNumber, "No number", "Room Office on L1 has no number.", "Give the room a number.")]
    [InlineData(RoomProblemKind.NoName, "No name", "Room (no number) on L1 has no name.", "Give the room a name.")]
    [InlineData(RoomProblemKind.DuplicateNumber, "Duplicate number", "Number 'A' is used by 2 rooms.", "Give each room its own number.")]
    public void Exact_labels_descriptions_and_actions(RoomProblemKind kind, string label, string description, string action)
    {
        var room = new RoomFacts(1, kind == RoomProblemKind.DuplicateNumber ? " A " : "", kind == RoomProblemKind.NoName ? "" : " Office ", "L1", kind != RoomProblemKind.NotPlaced, 0, kind == RoomProblemKind.Redundant);
        var rooms = kind == RoomProblemKind.DuplicateNumber ? new[] { room, room with { ElementId = 2, Number = "a" } } : new[] { room };
        var problem = RoomCheck.Check(rooms).First(p => p.Kind == kind);
        Assert.Equal(label, RoomCheck.Label(kind)); Assert.Equal(description, problem.Description); Assert.Equal(action, problem.SuggestedAction);
    }

    [Fact]
    public void Input_order_precedence_and_duplicates_include_unplaced_rooms()
    {
        var problems = RoomCheck.Check(new[] {
            new RoomFacts(9, " X ", null!, "", false, 0, true),
            new RoomFacts(3, "x", "", "", true, 0, true),
            new RoomFacts(4, null!, null!, "", true, 1e-9, false) });
        Assert.Equal(new[] { RoomProblemKind.NotPlaced, RoomProblemKind.DuplicateNumber, RoomProblemKind.Redundant, RoomProblemKind.NoName, RoomProblemKind.DuplicateNumber, RoomProblemKind.NotEnclosed, RoomProblemKind.NoNumber, RoomProblemKind.NoName }, problems.Select(p => p.Kind));
        Assert.Equal(new long[] { 9, 9, 3, 3, 3, 4, 4, 4 }, problems.Select(p => p.ElementId));
        Assert.Equal("Room has no number.", problems[6].Description);
        Assert.Equal("Room (no number) has no name.", problems[7].Description);
    }

    [Fact]
    public void Positive_area_above_boundary_and_trimmed_identity_are_valid() =>
        Assert.Empty(RoomCheck.Check(new[] { new RoomFacts(1, " 1 ", " A ", "", true, 1.0001e-9, false) }));
}
