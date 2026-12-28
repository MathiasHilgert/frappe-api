using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Erasures.EraseFiles;

/// <summary>Deletes the files of the businesses that were erased.</summary>
[System]
internal sealed record EraseFiles : ICommand<Result>;
