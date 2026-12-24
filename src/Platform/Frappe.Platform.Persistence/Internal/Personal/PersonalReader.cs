namespace Frappe.Platform.Persistence.Internal.Personal;

internal sealed class PersonalReader(PersonalDataProtector protector) : IPersonalReader
{
    public string? ReadInNoTenant(string table, string column, Guid rowId, string? stored) =>
        stored is null
            ? null
            : protector.Unprotect(PersonalDataProtector.NoTenant, new(table, column, rowId.ToString("D")), stored);
}
