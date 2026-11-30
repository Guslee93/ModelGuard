using System.IO;
using Autodesk.Revit.DB;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>
/// The once-per-delivery checks (BEP 4, 12.2, 14.1, 14.2, 14.9). Reads the model only; <see cref="DeliveryChecks"/>
/// decides pass or fail.
/// </summary>
public static class DeliveryChecklist
{
    /// <param name="modelPath">The model the settings belong to (the central model for a workshared local copy).</param>
    public static List<DeliveryCheckResult> Run(Document doc, DeliverySettings settings, string? modelPath)
    {
        string fileName = !string.IsNullOrEmpty(modelPath) ? Path.GetFileNameWithoutExtension(modelPath) : doc.Title;

        ForgeTypeId length = doc.GetUnits().GetFormatOptions(SpecTypeId.Length).GetUnitTypeId();
        bool metric = length == UnitTypeId.Millimeters || length == UnitTypeId.Centimeters || length == UnitTypeId.Decimeters ||
                      length == UnitTypeId.Meters || length == UnitTypeId.MetersCentimeters;

        // Shared coordinates of the project base point: where the project's local zero sits in NTM / NN2000.
        XYZ basePoint = BasePoint.GetProjectBasePoint(doc).Position;
        ProjectPosition position = doc.ActiveProjectLocation.GetProjectPosition(basePoint);

        var imports = new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
        var sheets = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
            .Where(s => !s.IsPlaceholder).Select(s => s.SheetNumber).OrderBy(n => n, StringComparer.Ordinal).ToList();

        return new List<DeliveryCheckResult>
        {
            DeliveryChecks.FileName(fileName, settings.FileNamePattern, settings.BuildingIds),
            DeliveryChecks.Coordinates(settings.BasePointNorthM, settings.BasePointEastM, settings.BasePointElevationM,
                Metres(position.NorthSouth), Metres(position.EastWest), Metres(position.Elevation), settings.ToleranceM),
            DeliveryChecks.Units(LabelUtils.GetLabelForUnit(length), metric),
            DeliveryChecks.Links(
                new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType)).GetElementCount(),
                imports.Count(i => i.IsLinked), imports.Count(i => !i.IsLinked),
                new FilteredElementCollector(doc).OfClass(typeof(ImageType)).GetElementCount()),
            DeliveryChecks.SheetNumbers(sheets, settings.SheetNumberPattern)
        };
    }

    private static double Metres(double feet) => UnitUtils.ConvertFromInternalUnits(feet, UnitTypeId.Meters);
}
