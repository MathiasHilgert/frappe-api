using Frappe.Platform.Application.Abstractions;

namespace Frappe.Translations.UnitTests.Texts;

/// <summary>A unit of work that is open when the test says so.</summary>
internal sealed class FakeUnitOfWork : IUnitOfWorkState
{
    public bool IsActive { get; set; }
}
