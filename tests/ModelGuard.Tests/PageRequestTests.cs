using System.Text.Json;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

public class PageRequestTests
{
    [Fact]
    public void Reads_a_fix_request()
    {
        PageRequest r = PageRequest.Parse("{\"cmd\":\"fix\",\"scan\":3,\"key\":12,\"value\":\"+0001=232.001-AVD.008\"}");
        Assert.Equal("fix", r.Command);
        Assert.Equal(3, r.Scan);
        Assert.Equal(12, r.Key);
        Assert.Equal("+0001=232.001-AVD.008", r.Value);
    }

    [Fact]
    public void Reads_export_keys_and_skips_anything_that_is_not_a_whole_number()
    {
        PageRequest r = PageRequest.Parse("{\"cmd\":\"export\",\"scan\":1,\"keys\":[0,2,\"x\",1.5,null,7],\"filter\":\"TFM\"}");
        Assert.Equal(new[] { 0, 2, 7 }, r.Keys);
        Assert.Equal("TFM", r.Filter);
    }

    [Fact]
    public void Missing_or_wrongly_typed_fields_get_safe_defaults()
    {
        // key -1 can never match an issue, so a request without one is refused rather than hitting row 0.
        PageRequest r = PageRequest.Parse("{\"cmd\":\"select\",\"key\":\"5\",\"value\":42}");
        Assert.Equal(-1, r.Key);
        Assert.Equal(0, r.Scan);
        Assert.Equal("", r.Value);
        Assert.Empty(r.Keys);
    }

    [Fact]
    public void Parse_Check()
    {
        // The check a bulk fix was asked for, so the window knows which plan to build.
        PageRequest r = PageRequest.Parse("{\"cmd\":\"fix\",\"scan\":3,\"key\":12,\"check\":\"CL-02\"}");
        Assert.Equal("CL-02", r.Check);
        Assert.Equal("", PageRequest.Parse("{\"cmd\":\"scan\"}").Check);
        Assert.Equal("", PageRequest.Parse("{\"cmd\":\"scan\",\"check\":7}").Check);
    }

    [Theory]
    [InlineData("\"ready\"")]
    [InlineData("[1,2]")]
    [InlineData("not json")]
    public void Anything_but_a_json_object_is_rejected(string json) =>
        Assert.ThrowsAny<JsonException>(() => PageRequest.Parse(json));
}
