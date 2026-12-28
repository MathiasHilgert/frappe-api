using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Widgets;

internal static class WidgetErrors
{
    public const string NoPartsCode = "widgets.widget.no_parts";
    public const string NameTakenCode = "widgets.widget.name_taken";
    public const string NotFoundCode = "widgets.widget.not_found";
    public const string NotActiveCode = "widgets.widget.not_active";
    public const string PartNotFoundCode = "widgets.widget.part_not_found";
    public const string NoDescriptionCode = "widgets.widget.no_description";
    public const string DescriptionIsOriginalCode = "widgets.widget.description_is_original";

    public const string LanguageNobodyReadsCode = "widgets.widget.language_nobody_reads";

    public const string CalibrationRunningCode = "widgets.widget.calibration_running";
    public const string CalibrationNotRunningCode = "widgets.widget.calibration_not_running";

    public const string PhotoUploadsOffCode = "widgets.photo.uploads_off";
    public const string PhotoNotUploadedCode = "widgets.photo.not_uploaded";
    public const string PhotoNotFoundCode = "widgets.photo.not_found";

    public static readonly Error PhotoUploadsOff = Error.BusinessRule(
        PhotoUploadsOffCode,
        "Photo uploads are not available to this business."
    );

    public static readonly Error PhotoNotUploaded = Error.Conflict(
        PhotoNotUploadedCode,
        "The photo has not been uploaded yet."
    );

    public static readonly Error LanguageNobodyReads = Error.Validation([
        new FieldError("language", LanguageNobodyReadsCode, "Nobody reads a description in this language."),
    ]);

    public static readonly Error NoParts = Error.BusinessRule(NoPartsCode, "A widget needs at least one part.");

    public static readonly Error NameTaken = Error.Conflict(NameTakenCode, "Another widget already has that name.");

    public static Error NotFound(WidgetId id) => Error.NotFound(NotFoundCode, $"Widget {id.Value} was not found.");

    public static Error PhotoNotFound(WidgetId id) =>
        Error.NotFound(PhotoNotFoundCode, $"Widget {id.Value} has no photo.");

    public static Error NotActive(WidgetId id) => Error.Conflict(NotActiveCode, $"Widget {id.Value} is not active.");

    public static Error NoDescription(WidgetId id) =>
        Error.NotFound(NoDescriptionCode, $"Nobody has said what widget {id.Value} is for.");

    public static Error DescriptionIsOriginal(WidgetId id) =>
        Error.Conflict(DescriptionIsOriginalCode, $"The description of widget {id.Value} is read as it was written.");

    public static Error CalibrationRunning(WidgetId id) =>
        Error.Conflict(CalibrationRunningCode, $"Widget {id.Value} is already being calibrated.");

    public static Error CalibrationNotRunning(WidgetId id) =>
        Error.Conflict(CalibrationNotRunningCode, $"Widget {id.Value} is not being calibrated.");

    public static Error PartNotFound(WidgetPartId id) =>
        Error.NotFound(PartNotFoundCode, $"Part {id.Value} was not found.");
}
