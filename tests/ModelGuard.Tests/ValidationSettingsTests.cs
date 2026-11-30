using System.Text.Json;
using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class ValidationSettingsTests
{
    [Fact]
    public void Tfm_structure_defaults_are_safe()
    {
        var tfm = new TfmRuleSettings();

        Assert.False(tfm.CheckStructure);
        Assert.Equal("", tfm.LocationParameter);
        Assert.Equal("", tfm.SystemParameter);
        Assert.Equal("", tfm.ComponentTypeParameter);
        Assert.Equal(new[] { 2, 6 }, tfm.LocationDigits);
        Assert.Empty(tfm.AllowedLocations);
        Assert.Null(tfm.PartParameters);
    }

    [Fact]
    public void Settings_without_Tfm_structure_keys_get_the_defaults()
    {
        var s = ValidationSettings.Parse("""{ "Tfm": { "ParameterName": "TFM" } }""");

        Assert.False(s.Tfm.CheckStructure);
        Assert.Equal("", s.Tfm.LocationParameter);
        Assert.Equal("", s.Tfm.SystemParameter);
        Assert.Equal("", s.Tfm.ComponentTypeParameter);
        Assert.Equal(new[] { 2, 6 }, s.Tfm.LocationDigits);
        Assert.Empty(s.Tfm.AllowedLocations);
        Assert.Null(s.Tfm.PartParameters);
    }

    [Fact]
    public void Null_allowed_locations_are_removed_from_json()
    {
        var s = ValidationSettings.Parse("""{ "Tfm": { "AllowedLocations": [null, "01"] } }""");

        Assert.Equal(new[] { "01" }, s.Tfm.AllowedLocations);
    }

    [Fact]
    public void Tfm_part_parameters_are_read_in_order_but_not_serialized()
    {
        const string json = """
        {
          "Tfm": {
            "LocationParameter": "Plasserings-ID",
            "SystemParameter": "Systemforekomst-ID",
            "ComponentTypeParameter": "Komponenttype-ID"
          }
        }
        """;

        ValidationSettings s = ValidationSettings.Parse(json);

        Assert.Equal(new[] { "Plasserings-ID", "Systemforekomst-ID", "Komponenttype-ID" }, s.Tfm.PartParameters);
        Assert.DoesNotContain("\"PartParameters\"", ValidationSettings.Serialize(s));
    }

    [Theory]
    [InlineData("Plasserings-ID", "", "", true)]
    [InlineData("Plasserings-ID", "Systemforekomst-ID", "Komponenttype-ID", false)]
    [InlineData("", "", "", false)]
    public void Tfm_structure_requires_all_three_part_names_or_none(string location, string system, string component, bool invalid)
    {
        var s = new ValidationSettings
        {
            Tfm = new TfmRuleSettings
            {
                Enabled = true,
                CheckStructure = true,
                LocationParameter = location,
                SystemParameter = system,
                ComponentTypeParameter = component
            }
        };

        Assert.Equal(invalid, s.Validate().Contains(
            "TFM: enter all three part parameters (location, system, component type), or none."));
    }

    [Fact]
    public void Tfm_structure_requires_location_digits()
    {
        var s = new ValidationSettings
        {
            Tfm = new TfmRuleSettings { Enabled = true, CheckStructure = true, LocationDigits = new() }
        };

        Assert.Contains("TFM: location digits must be one or more positive numbers, e.g. 2 or 6.", s.Validate());
    }

    [Fact]
    public void Tfm_format_copies_location_digits_and_trims_non_empty_allowed_locations()
    {
        var tfm = new TfmRuleSettings
        {
            LocationDigits = new() { 2, 4 },
            AllowedLocations = new() { " 01 ", "", "   ", "02" }
        };

        TfmFormat format = tfm.Format();
        tfm.LocationDigits[0] = 6;
        tfm.AllowedLocations[0] = "03";

        Assert.Equal(new[] { 2, 4 }, format.LocationDigits);
        Assert.Equal(new[] { "01", "02" }, format.AllowedLocations);
    }

    [Fact]
    public void Settings_file_from_v0_1_without_scope_gets_safe_defaults()
    {
        // Shape of a settings file written by v0.1.0, before Scope existed.
        const string v01 = """
        {
          "DoorFireRating": { "Enabled": true, "ParameterName": "Fire Rating", "Scope": "HostWallFireRated" },
          "Tfm": { "ParameterName": "TFM", "Categories": [ "OST_Walls" ] },
          "Mmi": { "ParameterName": "MMI", "AllowedValues": [ "300" ] }
        }
        """;

        ValidationSettings s = ValidationSettings.Parse(v01);

        Assert.Equal("", s.Scope.Phase);
        Assert.True(s.Scope.IncludeExisting);
        Assert.False(s.Scope.IncludeDemolished);
        Assert.False(s.Scope.IncludeTemporary);
        Assert.Equal(DesignOptionScope.MainAndPrimary, s.Scope.DesignOptions);
        Assert.Equal(new[] { "OST_Walls" }, s.Tfm.Categories);
        Assert.Equal(new[] { "300" }, s.Mmi.AllowedValues);
    }

    [Fact]
    public void Scope_is_read_from_json_with_enum_names_comments_and_trailing_commas()
    {
        const string json = """
        {
          // project-specific scope
          "Scope": { "Phase": "Phase 2", "IncludeDemolished": true, "DesignOptions": "MainModelOnly", },
        }
        """;

        ValidationSettings s = ValidationSettings.Parse(json);

        Assert.Equal("Phase 2", s.Scope.Phase);
        Assert.True(s.Scope.IncludeDemolished);
        Assert.Equal(DesignOptionScope.MainModelOnly, s.Scope.DesignOptions);
    }

    [Fact]
    public void Defaults_survive_a_round_trip()
    {
        ValidationSettings s = ValidationSettings.Parse(ValidationSettings.Serialize(new ValidationSettings()));

        Assert.Equal(DesignOptionScope.MainAndPrimary, s.Scope.DesignOptions);
        Assert.Equal(FireRatingScope.HostWallFireRated, s.DoorFireRating.Scope);
        Assert.Equal("TFM", s.Tfm.ParameterName);
        Assert.Equal("MMI", s.Mmi.ParameterName);
        Assert.Equal(11, s.Mmi.AllowedValues.Count);
    }

    [Fact]
    public void Defaults_are_written_with_readable_enum_names()
    {
        string json = ValidationSettings.Serialize(new ValidationSettings());
        Assert.Contains("\"DesignOptions\": \"MainAndPrimary\"", json);
    }

    [Fact]
    public void Unknown_enum_value_is_rejected_not_silently_defaulted()
    {
        Assert.ThrowsAny<JsonException>(() =>
            ValidationSettings.Parse("""{ "Scope": { "DesignOptions": "PrimaryOnly" } }"""));
    }

    [Theory]
    [InlineData("2 HR", true)]
    [InlineData("EI 60", true)]
    [InlineData("NR", false)]
    [InlineData(" nr ", false)]
    [InlineData("-", false)]
    [InlineData("ingen", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Not_rated_values_do_not_count_as_a_fire_rating(string? value, bool rated) =>
        Assert.Equal(rated, new DoorFireRatingSettings().IsRated(value));

    [Fact]
    public void Settings_file_without_NotRatedValues_gets_the_defaults()
    {
        var s = ValidationSettings.Parse("""{ "DoorFireRating": { "Enabled": true } }""");
        Assert.Contains("NR", s.DoorFireRating.NotRatedValues);
    }

    [Fact]
    public void System_number_settings_reach_the_format_and_are_validated()
    {
        ValidationSettings s = ValidationSettings.Parse(
            """{ "Tfm": { "Enabled": true, "CheckStructure": true, "CheckSystemNumber": true, "ApprovedSystemNumbers": [ " 2330.002 ", "", null, "2330-2" ] } }""");
        TfmFormat format = s.Tfm.Format();
        Assert.True(format.CheckSystemNumber);
        Assert.Equal(new[] { "2330.002", "2330-2" }, format.ApprovedSystemNumbers);
        Assert.Contains("TFM: approved system number '2330-2' should look like 2330.002.", s.Validate());
        Assert.False(new ValidationSettings().Tfm.CheckSystemNumber);
    }

    [Fact]
    public void Approved_system_numbers_are_only_validated_while_the_check_is_on()
    {
        ValidationSettings off = ValidationSettings.Parse(
            """{ "Tfm": { "Enabled": true, "CheckStructure": true, "CheckSystemNumber": false, "ApprovedSystemNumbers": [ "2330-2" ] } }""");
        Assert.DoesNotContain(off.Validate(), p => p.Contains("approved system number"));
        ValidationSettings sub = ValidationSettings.Parse(
            """{ "Tfm": { "Enabled": true, "CheckStructure": true, "CheckSystemNumber": true, "ApprovedSystemNumbers": [ "2420.002.04" ] } }""");
        Assert.DoesNotContain(sub.Validate(), p => p.Contains("approved system number"));
    }
}
