using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Infrastructure.Persistence;

internal sealed class IdentityConstraints : IConstraintErrors
{
    public const string OneSubjectPerRegistration = "pk_subjects";
    public const string OneSubjectPerLink = "ix_subjects_link_id";
    public const string UniqueEmail = "ix_accounts_email_lookup";
    public const string OneRecoveryPerChange = "ix_account_recoveries_email_change_id";

    public IReadOnlyDictionary<string, Error> Map { get; } =
        new Dictionary<string, Error>(StringComparer.Ordinal)
        {
            [OneSubjectPerRegistration] = SubjectErrors.Exists,
            [OneSubjectPerLink] = SubjectErrors.LinkUsed,
            [UniqueEmail] = SubjectErrors.EmailTaken,
            [OneRecoveryPerChange] = RecoveryErrors.NothingToGiveBack,
        };
}
