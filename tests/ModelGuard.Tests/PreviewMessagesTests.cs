using System.Text.Json;
using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>
/// The messages between the preview page and C#: what the page sends, and what the page is shown. The page is not
/// trusted, so a message that cannot be read is refused rather than half-understood.
/// </summary>
public class PreviewMessagesTests
{
    private static ProposedChange Row(int row, FixLevel level = FixLevel.Auto, string oldValue = "=360,001-DR001",
        string newValue = "=360.001-DR001", bool selected = true, bool typeParameter = false, int affected = 1) =>
        new(row, 1000 + row, "uid-" + row, "Door " + (100 + row), "Doors",
            typeParameter ? 500 + row : 1000 + row, typeParameter ? "Type " + row : "Door " + (100 + row),
            typeParameter, affected, "TFM", 300000 + row, oldValue, newValue, level,
            "the project pattern uses a period", selected);

    private static BatchPlan Plan(IReadOnlyList<ProposedChange>? changes = null,
        IReadOnlyList<SkippedChange>? skipped = null) =>
        new("CL-02", "TFM format", changes ?? new[] { Row(0) },
            skipped ?? Array.Empty<SkippedChange>());

    // ---- what the page sends

    [Fact]
    public void Parse_Apply_ReadsRows()
    {
        PreviewRequest request = PreviewRequest.Parse(
            "{\"cmd\":\"apply\",\"plan\":\"9f2c\",\"rows\":[{\"row\":0,\"value\":\"a\"},{\"row\":2,\"value\":\"b\"}]}");

        Assert.Equal("apply", request.Command);
        Assert.Equal("9f2c", request.Plan);
        Assert.Equal(new[] { 0, 2 }, request.Rows.Select(r => r.Row));
        Assert.Equal(new[] { "a", "b" }, request.Rows.Select(r => r.Value));
        Assert.False(request.Malformed);
    }

    [Fact]
    public void Parse_CancelAndReady()
    {
        Assert.Equal("cancel", PreviewRequest.Parse("{\"cmd\":\"cancel\",\"plan\":\"9f2c\"}").Command);
        Assert.Equal("ready", PreviewRequest.Parse("{\"cmd\":\"ready\"}").Command);
    }

    [Fact]
    public void Parse_WrongTypes_SafeDefaults()
    {
        PreviewRequest request = PreviewRequest.Parse("{\"cmd\":5,\"plan\":null,\"rows\":\"nope\"}");

        Assert.Equal("", request.Command);
        Assert.Equal("", request.Plan);
        Assert.Empty(request.Rows);
        Assert.False(request.Malformed);
    }

    [Fact]
    public void Parse_RowsNotArray_Empty()
    {
        // Like PageRequest's "keys": a field that is not a list is simply empty, not an error.
        PreviewRequest notAnArray = PreviewRequest.Parse("{\"cmd\":\"apply\",\"plan\":\"9f2c\",\"rows\":{\"row\":0}}");
        Assert.Empty(notAnArray.Rows);
        Assert.False(notAnArray.Malformed);

        PreviewRequest notAList = PreviewRequest.Parse("{\"cmd\":\"apply\",\"plan\":\"9f2c\",\"rows\":\"nope\"}");
        Assert.Empty(notAList.Rows);
        Assert.False(notAList.Malformed);
    }

    [Fact]
    public void Parse_BadRowEntry_Malformed()
    {
        // The good row is kept, the bad one is dropped, and the message is marked malformed so the gate refuses it.
        PreviewRequest request = PreviewRequest.Parse(
            "{\"cmd\":\"apply\",\"plan\":\"9f2c\",\"rows\":[{\"row\":0,\"value\":\"a\"},{\"row\":\"x\",\"value\":\"b\"}]}");

        Assert.True(request.Malformed);
        Assert.Equal(new[] { 0 }, request.Rows.Select(r => r.Row));

        PreviewRequest notAnObject = PreviewRequest.Parse("{\"cmd\":\"apply\",\"plan\":\"9f2c\",\"rows\":[\"nope\"]}");
        Assert.True(notAnObject.Malformed);
        Assert.Empty(notAnObject.Rows);

        PreviewRequest noValue = PreviewRequest.Parse("{\"cmd\":\"apply\",\"plan\":\"9f2c\",\"rows\":[{\"row\":0}]}");
        Assert.True(noValue.Malformed);
        Assert.Empty(noValue.Rows);
    }

    [Fact]
    public void Parse_NotObject_Throws()
    {
        Assert.ThrowsAny<JsonException>(() => PreviewRequest.Parse("[1,2]"));
        Assert.ThrowsAny<JsonException>(() => PreviewRequest.Parse("\"ready\""));
        Assert.ThrowsAny<JsonException>(() => PreviewRequest.Parse("not json"));
    }

    // ---- what the page is shown

    [Fact]
    public void Build_HasTheShapeThePageReads()
    {
        using JsonDocument doc = JsonDocument.Parse(PreviewData.Build(Plan(), "9f2c4a71be05d386a1c9d4e7f2b6083a"));
        JsonElement root = doc.RootElement;

        Assert.Equal("preview", root.GetProperty("type").GetString());
        Assert.Equal("9f2c4a71be05d386a1c9d4e7f2b6083a", root.GetProperty("plan").GetString());
        Assert.Equal("CL-02", root.GetProperty("check").GetString());
        Assert.Equal("TFM format", root.GetProperty("name").GetString());
        Assert.Single(root.GetProperty("rows").EnumerateArray());
        Assert.Empty(root.GetProperty("skipped").EnumerateArray());

        JsonElement row = root.GetProperty("rows")[0];
        Assert.Equal(0, row.GetProperty("row").GetInt32());
        Assert.Equal(1000, row.GetProperty("element").GetInt64());
        Assert.Equal("Door 100", row.GetProperty("name").GetString());
        Assert.Equal("Doors", row.GetProperty("category").GetString());
        Assert.Equal("Instance", row.GetProperty("scope").GetString());
        Assert.Equal("TFM", row.GetProperty("parameter").GetString());
        Assert.Equal("=360,001-DR001", row.GetProperty("old").GetString());
        Assert.Equal("=360.001-DR001", row.GetProperty("new").GetString());
        Assert.Equal("Auto", row.GetProperty("level").GetString());
        Assert.Equal("the project pattern uses a period", row.GetProperty("reason").GetString());
        Assert.True(row.GetProperty("ticked").GetBoolean());
    }

    [Fact]
    public void Build_ValuesAreJsonEscaped()
    {
        // A parameter value can look like HTML. It has to reach the page as text, never as markup.
        BatchPlan plan = Plan(new[] { Row(0, oldValue: "</script><b>x</b>") });

        string json = PreviewData.Build(plan, "9f2c");

        Assert.DoesNotContain("</script>", json);
        using JsonDocument doc = JsonDocument.Parse(json);
        Assert.Equal("</script><b>x</b>", doc.RootElement.GetProperty("rows")[0].GetProperty("old").GetString());
    }

    [Fact]
    public void Build_TypeRow_ScopeNamesAffectedCount()
    {
        BatchPlan plan = Plan(new[] { Row(0, typeParameter: true, affected: 12), Row(1) });

        using JsonDocument doc = JsonDocument.Parse(PreviewData.Build(plan, "9f2c"));
        JsonElement[] rows = doc.RootElement.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal("Type \u00b7 affects 12 elements", rows[0].GetProperty("scope").GetString());
        Assert.Equal("Instance", rows[1].GetProperty("scope").GetString());
    }

    [Fact]
    public void Build_SuggestedRowIsMarkedSuggested()
    {
        BatchPlan plan = Plan(new[] { Row(0, FixLevel.Suggested, "", "300") });

        using JsonDocument doc = JsonDocument.Parse(PreviewData.Build(plan, "9f2c"));

        Assert.Equal("Suggested", doc.RootElement.GetProperty("rows")[0].GetProperty("level").GetString());
    }

    [Fact]
    public void Build_TickedMatchesPlan()
    {
        // A row that is not selected, or that has no value, is not ticked: the page cannot apply it.
        BatchPlan plan = Plan(new[]
        {
            Row(0),
            Row(1, selected: false),
            Row(2, newValue: ""),
            Row(3, FixLevel.Suggested, "", "300")
        });

        using JsonDocument doc = JsonDocument.Parse(PreviewData.Build(plan, "9f2c"));
        JsonElement[] rows = doc.RootElement.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal(4, rows.Length);
        Assert.True(rows[0].GetProperty("ticked").GetBoolean());
        Assert.False(rows[1].GetProperty("ticked").GetBoolean());
        Assert.False(rows[2].GetProperty("ticked").GetBoolean());
        Assert.True(rows[3].GetProperty("ticked").GetBoolean());
        Assert.Equal(new[] { 0, 3 }, plan.Ticked.Select(c => c.Row));
    }

    [Fact]
    public void Build_ListsTheSkippedElements()
    {
        BatchPlan plan = Plan(new[] { Row(0) },
            new[] { new SkippedChange(352300, "Door 120", "this element is in a group placed 4 times.") });

        using JsonDocument doc = JsonDocument.Parse(PreviewData.Build(plan, "9f2c"));
        JsonElement skipped = Assert.Single(doc.RootElement.GetProperty("skipped").EnumerateArray());

        Assert.Equal(352300, skipped.GetProperty("element").GetInt64());
        Assert.Equal("Door 120", skipped.GetProperty("name").GetString());
        Assert.Equal("this element is in a group placed 4 times.", skipped.GetProperty("reason").GetString());
    }
}
