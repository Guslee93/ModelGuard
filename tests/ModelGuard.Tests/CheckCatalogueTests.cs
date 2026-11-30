using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class CheckCatalogueTests
{
    [Fact]
    public void Catalogue_MatchesFrozenOrderAndMetadata()
    {
        var expected = new[]
        {
            new CheckDefinition("CL-01", "TFM missing", "Classification and coding", Severity.Critical, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("CL-02", "TFM format", "Classification and coding", Severity.Critical, FixLevel.Auto, CheckLevel.Element),
            new CheckDefinition("CL-03", "TFM type and instance disagree", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("CL-04", "Duplicate TFM component number", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("CL-05", "NS 3451 code missing or not in the code table", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("CL-07", "Mark duplicated", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("CL-08", "Required parameter empty", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("CL-10", "TFM not on the approved code list", "Classification and coding", Severity.Critical, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("CL-11", "TFM system number needs a project decision", "Classification and coding", Severity.Warning, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("MM-01", "MMI missing or not valid", "MMI", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("MM-02", "MMI below target", "MMI", Severity.Info, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("FR-01", "Door fire rating missing", "Fire", Severity.Critical, FixLevel.Auto, CheckLevel.Element),
            new CheckDefinition("FR-02", "Door rating below host wall", "Fire", Severity.Critical, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("RM-01", "Room number missing or duplicated", "Rooms and areas", Severity.Critical, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("RM-03", "Room name missing", "Rooms and areas", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("RM-04", "Rooms unplaced, not enclosed or redundant", "Rooms and areas", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("MH-01", "Revit warnings", "Model health", Severity.Warning, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("MH-02", "Identical instances in the same place", "Model health", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("MH-03", "Phantom infill walls", "Model health", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("MH-04", "In-place families", "Model health", Severity.Info, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("MH-05", "Imported CAD", "Model health", Severity.Warning, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("MH-06", "Unused families and types", "Model health", Severity.Info, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("MH-07", "Unnamed reference planes", "Model health", Severity.Info, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("CS-01", "Grids, levels or links not pinned", "Coordination and setup", Severity.Warning, FixLevel.Auto, CheckLevel.Element),
            new CheckDefinition("CS-02", "Elements far from the internal origin", "Coordination and setup", Severity.Critical, FixLevel.Guided, CheckLevel.Element),
            new CheckDefinition("CS-03", "Revit links not on their own workset", "Coordination and setup", Severity.Info, FixLevel.Suggested, CheckLevel.Element),
            new CheckDefinition("SET-01", "Setup problem", "Setup", Severity.Critical, FixLevel.Guided, CheckLevel.Model),
            new CheckDefinition("DL-01", "File name", "Delivery", Severity.Warning, FixLevel.Report, CheckLevel.Model),
            new CheckDefinition("DL-02", "Units", "Delivery", Severity.Critical, FixLevel.Report, CheckLevel.Model),
            new CheckDefinition("DL-03", "Coordinates", "Delivery", Severity.Critical, FixLevel.Report, CheckLevel.Model),
            new CheckDefinition("DL-04", "Links and imports", "Delivery", Severity.Warning, FixLevel.Report, CheckLevel.Model),
            new CheckDefinition("DL-05", "Sheet numbers", "Delivery", Severity.Warning, FixLevel.Report, CheckLevel.Model),
        };
        Assert.Equal(expected, CheckCatalogue.All);
    }

    [Fact]
    public void Ids_AreUnique() => Assert.Equal(CheckCatalogue.All.Count, CheckCatalogue.All.Select(c => c.Id).Distinct().Count());

    [Fact]
    public void Ids_FollowPattern() => Assert.All(CheckCatalogue.All, c => Assert.Matches(@"^[A-Z]{2,3}-\d{2}$", c.Id));

    [Theory]
    [InlineData("CL-01")]
    [InlineData("CL-02")]
    [InlineData("CL-03")]
    [InlineData("CL-04")]
    [InlineData("CL-05")]
    [InlineData("CL-07")]
    [InlineData("CL-08")]
    [InlineData("MM-01")]
    [InlineData("MM-02")]
    [InlineData("FR-01")]
    [InlineData("FR-02")]
    [InlineData("RM-04")]
    [InlineData("MH-01")]
    [InlineData("MH-02")]
    [InlineData("MH-03")]
    [InlineData("MH-04")]
    [InlineData("MH-05")]
    [InlineData("MH-06")]
    [InlineData("MH-07")]
    [InlineData("CS-01")]
    [InlineData("CS-02")]
    [InlineData("CS-03")]
    public void Prd20Check_IsInCatalogue(string id) => Assert.NotNull(CheckCatalogue.Find(id));

    [Fact]
    public void Catalogue_Has32Checks() => Assert.Equal(32, CheckCatalogue.All.Count);

    [Fact]
    public void Cl02_IsCriticalAuto()
    {
        var check = Assert.IsType<CheckDefinition>(CheckCatalogue.Find("CL-02"));
        Assert.Equal(Severity.Critical, check.Severity);
        Assert.Equal(FixLevel.Auto, check.FixLevel);
    }

    [Fact]
    public void Fr02_IsCriticalGuided()
    {
        var check = Assert.IsType<CheckDefinition>(CheckCatalogue.Find("FR-02"));
        Assert.Equal(Severity.Critical, check.Severity);
        Assert.Equal(FixLevel.Guided, check.FixLevel);
    }

    [Fact]
    public void Mh04_IsInfo() => Assert.Equal(Severity.Info, CheckCatalogue.Find("MH-04")!.Severity);

    [Fact]
    public void Set01_IsModelLevelCritical()
    {
        var check = Assert.IsType<CheckDefinition>(CheckCatalogue.Find("SET-01"));
        Assert.Equal(CheckLevel.Model, check.Level);
        Assert.Equal(Severity.Critical, check.Severity);
    }

    [Fact]
    public void DeliveryChecks_AreModelLevelReport()
    {
        var checks = CheckCatalogue.All.Where(c => c.Id.StartsWith("DL-", StringComparison.Ordinal)).ToArray();
        Assert.Equal(5, checks.Length);
        Assert.All(checks, c => { Assert.Equal(CheckLevel.Model, c.Level); Assert.Equal(FixLevel.Report, c.FixLevel); });
    }

    [Fact]
    public void UnknownOrLowercase_IsNull()
    {
        Assert.Null(CheckCatalogue.Find("XX-99"));
        Assert.Null(CheckCatalogue.Find("cl-02"));
    }

    [Fact]
    public void EveryCheck_HasNameAndGroup() => Assert.All(CheckCatalogue.All, c =>
    {
        Assert.False(string.IsNullOrWhiteSpace(c.Name));
        Assert.False(string.IsNullOrWhiteSpace(c.Group));
    });
}
