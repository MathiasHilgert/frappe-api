using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>What the audit writes of a field comes from its type, and what nobody classified is not shown.</summary>
public sealed class AuditFieldsTests
{
    internal enum HostelKind
    {
        Small = 0,
    }

    [Test]
    [Arguments("rooms", AuditTreatment.Kept)]
    [Arguments("opened_at", AuditTreatment.Kept)]
    [Arguments("closed_on", AuditTreatment.Kept)]
    [Arguments("kind", AuditTreatment.Kept)]
    [Arguments("title", AuditTreatment.Kept)]
    [Arguments("door_key", AuditTreatment.Secret)]
    [Arguments("seal", AuditTreatment.Secret)]
    [Arguments("guest", AuditTreatment.Personal)]
    [Arguments("remark", AuditTreatment.Hidden)]
    [Arguments("photo", AuditTreatment.Hidden)]
    [Arguments("motto", AuditTreatment.Kept)]
    [Arguments("visits", AuditTreatment.Excluded)]
    [Arguments("address.street", AuditTreatment.Kept)]
    [Arguments("address.holder", AuditTreatment.Personal)]
    [Arguments("beds.width", AuditTreatment.Kept)]
    [Arguments("beds.pin", AuditTreatment.Secret)]
    [Arguments("vault.combination", AuditTreatment.Secret)]
    [Arguments("keyring.combination", AuditTreatment.Secret)]
    [Arguments("noise.level", AuditTreatment.Excluded)]
    public async Task Field_IsTreatedByWhatItIs(string name, object treatment)
    {
        await Assert.That(Field(name).Treatment).IsEqualTo((AuditTreatment)treatment);
    }

    [Test]
    public async Task KeyVersionAndWhatThePlatformKeeps_AreNoFields()
    {
        var names = Fields<Hostel>().Select(field => field.Name).ToArray();

        await Assert.That(names).DoesNotContain("id");
        await Assert.That(names).DoesNotContain("version");
        await Assert.That(names).DoesNotContain("beds.hostel_id");
        await Assert.That(names.Where(name => name.Contains("protected", StringComparison.Ordinal))).IsEmpty();
        await Assert.That(names.Where(name => name.Contains("lookup", StringComparison.Ordinal))).IsEmpty();
        await Assert.That(names.Where(name => name.Contains("tenant", StringComparison.Ordinal))).IsEmpty();
        // The id of a part is one: it says which of them changed.
        await Assert.That(names).Contains("beds.id");
        await Assert.That(names.Length).IsEqualTo(20);
    }

    [Test]
    public async Task WhatIsLeftOut_SaysWhy()
    {
        await Assert.That(Field("visits").Reason).IsEqualTo("A counter.");
        await Assert.That(Field("noise.level").Reason).IsEqualTo("It never stops.");
        await Assert.That(AuditFields.WhyExcluded(Entity<Counter>())).IsEqualTo("It only counts.");
        await Assert.That(AuditFields.WhyExcluded(Entity<Hostel>())).IsNull();
    }

    [Test]
    public async Task OnlyAnAggregateTheApplicationWrites_IsAudited()
    {
        await Assert.That(AuditFields.IsAudited(Entity<Hostel>())).IsTrue();
        await Assert.That(AuditFields.IsAudited(Entity<Bed>())).IsFalse();
        await Assert.That(AuditFields.IsAudited(Entity<Region>())).IsFalse();
    }

    [Test]
    public async Task ColumnWithNoProperty_IsNotForgottenInSilence()
    {
        var failure = await Assert.That(() => Fields<Diary>()).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("_note");
    }

    [Test]
    public async Task KeyOfAPart_ThatMayNotBeShown_StopsTheModel()
    {
        var failure = await Assert.That(() => Fields<Phonebook>()).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("Contact.Number");
    }

    private static IEntityType Entity<T>()
    {
        using var context = new HostelDbContext();
        return context.Model.FindEntityType(typeof(T))!;
    }

    private static AuditField Field(string name) =>
        Fields<Hostel>().Single(field => string.Equals(field.Name, name, StringComparison.Ordinal));

    private static List<AuditField> Fields<T>() => [.. AuditFields.Of(Entity<T>())];

    internal sealed record Title(string Value) : IValueObject<string>
    {
        public static Title FromStorage(string value) => new(value);
    }

    [Secret]
    internal sealed record DoorKey(string Value) : IValueObject<string>
    {
        public static DoorKey FromStorage(string value) => new(value);
    }

    [Personal]
    internal sealed record Guest(string Value) : IValueObject<string>
    {
        public static Guest FromStorage(string value) => new(value);

        public override string ToString() => "***";
    }

    internal sealed class Address
    {
        public Title? Street { get; private set; }

        public Guest? Holder { get; private set; }
    }

    internal sealed class Vault
    {
        public int Combination { get; private set; }
    }

    [Secret]
    internal sealed class Keyring
    {
        public int Combination { get; private set; }
    }

    internal sealed class Noise
    {
        public int Level { get; private set; }
    }

    internal sealed class Bed(Guid id) : Entity<Guid>(id)
    {
        public Guid HostelId { get; private set; }

        public int Width { get; private set; }

        [Secret]
        public int Pin { get; private set; }
    }

    internal sealed class Hostel(Guid id) : AggregateRoot<Guid>(id)
    {
        public int? Rooms { get; private set; }

        public DateTimeOffset OpenedAt { get; private set; }

        public DateOnly? ClosedOn { get; private set; }

        public HostelKind Kind { get; private set; }

        public Title? Title { get; private set; }

        public DoorKey? DoorKey { get; private set; }

        [Secret]
        public string? Seal { get; private set; }

        public Guest? Guest { get; private set; }

        public string? Remark { get; private set; }

        public byte[]? Photo { get; private set; }

        [Auditable]
        public string? Motto { get; private set; }

        [NotAudited("A counter.")]
        public int Visits { get; private set; }

        public Address? Address { get; private set; }

        [Secret]
        public Vault? Vault { get; private set; }

        public Keyring? Keyring { get; private set; }

        [NotAudited("It never stops.")]
        public Noise? Noise { get; private set; }

        public List<Bed> Beds { get; private set; } = [];
    }

    [NotAudited("It only counts.")]
    internal sealed class Counter(Guid id) : AggregateRoot<Guid>(id);

    internal sealed class Diary(Guid id) : AggregateRoot<Guid>(id)
    {
        private string? _note;

        public void Write(string note) => _note = note;

        public override string ToString() => _note ?? string.Empty;
    }

    internal sealed class Contact
    {
        public string Number { get; private set; } = string.Empty;
    }

    internal sealed class Phonebook(Guid id) : AggregateRoot<Guid>(id)
    {
        public List<Contact> Contacts { get; } = [];
    }

    internal sealed class Region(Guid id) : AggregateRoot<Guid>(id);

    internal sealed class HostelConfiguration : IEntityTypeConfiguration<Hostel>
    {
        public void Configure(EntityTypeBuilder<Hostel> builder)
        {
            builder.HasKey(hostel => hostel.Id);
            builder.HasPersonalLookup(hostel => hostel.Guest!);
            builder.OwnsOne(hostel => hostel.Address);
            builder.OwnsOne(hostel => hostel.Vault);
            builder.OwnsOne(hostel => hostel.Keyring);
            builder.OwnsOne(hostel => hostel.Noise);
            builder.HasMany(hostel => hostel.Beds).WithOne().HasForeignKey(bed => bed.HostelId);
        }
    }

    internal sealed class BedConfiguration : IEntityTypeConfiguration<Bed>
    {
        public void Configure(EntityTypeBuilder<Bed> builder) => builder.HasKey(bed => bed.Id);
    }

    internal sealed class CounterConfiguration : IEntityTypeConfiguration<Counter>
    {
        public void Configure(EntityTypeBuilder<Counter> builder) => builder.HasKey(counter => counter.Id);
    }

    internal sealed class DiaryConfiguration : IEntityTypeConfiguration<Diary>
    {
        public void Configure(EntityTypeBuilder<Diary> builder)
        {
            builder.HasKey(diary => diary.Id);
            builder.Property<string?>("_note");
        }
    }

    internal sealed class PhonebookConfiguration : IEntityTypeConfiguration<Phonebook>
    {
        public void Configure(EntityTypeBuilder<Phonebook> builder)
        {
            builder.HasKey(book => book.Id);
            builder.OwnsMany(
                book => book.Contacts,
                contact =>
                {
                    contact.WithOwner().HasForeignKey("BookId");
                    contact.HasKey("BookId", nameof(Contact.Number));
                }
            );
        }
    }

    internal sealed class RegionConfiguration : IEntityTypeConfiguration<Region>
    {
        public void Configure(EntityTypeBuilder<Region> builder)
        {
            builder.IsGlobal(GlobalAccess.ReadOnly);
            builder.HasKey(region => region.Id);
        }
    }

    private sealed class HostelDbContext()
        : ModuleDbContext(new DbContextOptionsBuilder<HostelDbContext>().UseNpgsql("Host=unused").Options, "platform");
}
