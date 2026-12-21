using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Profile.GetProfile;

internal interface IGetProfileQueryService
{
    /// <summary>The account of the subject, with what is in force at that moment and they have not accepted.</summary>
    Task<ProfileResponse?> GetAsync(SubjectId id, DateTimeOffset now, CancellationToken cancellationToken);
}
