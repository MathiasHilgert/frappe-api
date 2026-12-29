using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Application.Logos.RefuseLogo;
using Frappe.Businesses.Application.Logos.ShowLogo;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Profiles.Events;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Media.Contracts.Commands;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.UnitTests.Logos;

/// <summary>What a business does with its logo, what Media is told of it, and what comes back late.</summary>
public sealed class LogoTests
{
    private static readonly byte[] Png = [1, 2, 3];

    private readonly PictureId _first = new(Guid.CreateVersion7());
    private readonly PictureId _second = new(Guid.CreateVersion7());
    private readonly Profile _profile = BusinessBuilder.Profile(BusinessId.New());
    private readonly FakeBusinesses _businesses = new();
    private readonly SentMessages _sent = new();
    private readonly TestPrincipal _media;

    public LogoTests()
    {
        _businesses.Profiles.Add(_profile);
        _media = new(
            PrincipalKind.System,
            "media",
            new(_profile.Id.Value),
            new HashSet<string>(StringComparer.Ordinal)
        );
    }

    private LogoKeeper Keeper => new(_sent);

    [Test]
    public async Task FirstLogo_IsPrepared_AndThenSeen()
    {
        Choose(_first);
        var preparing = Shown();
        await ShowAsync(_first, 1);

        await Assert.That(preparing).IsEqualTo(new(_first.Value, LogoState.Preparing, null, null, null));
        await Assert
            .That(Shown())
            .IsEqualTo(new(_first.Value, LogoState.Ready, null, At(_first, 512), At(_first, 128)));
        await Assert.That(_sent.All.Single()).IsEqualTo(Used(_first, 1));
        await Assert.That(_profile.DomainEvents.OfType<LogoChanged>()).Count().IsEqualTo(1);
        await Assert.That(_businesses.MailLogo).IsEquivalentTo(Png);
        await Assert.That(_businesses.Cards).Count().IsEqualTo(1);
    }

    [Test]
    public async Task SameLogoAgain_ChangesNothing()
    {
        Choose(_first);
        Choose(_first);
        await ShowAsync(_first, 1);
        Choose(_first);

        await Assert.That(_sent.All).Count().IsEqualTo(1);
        await Assert.That(_profile.LogoRevision.Value).IsEqualTo(1);
    }

    /// <summary>The one before is seen until the new one is ready, and only then is it let go.</summary>
    [Test]
    public async Task AnotherLogo_TakesItsPlace_OnceItIsReady()
    {
        Choose(_first);
        await ShowAsync(_first, 1);
        _sent.All.Clear();

        Choose(_second);
        var meanwhile = Shown();
        var asked = _sent.All.ToArray();
        await ShowAsync(_second, 2);

        await Assert
            .That(meanwhile)
            .IsEqualTo(new(_second.Value, LogoState.Preparing, null, At(_first, 512), At(_first, 128)));
        await Assert.That(asked.Single()).IsEqualTo(Used(_second, 2));
        await Assert.That(_sent.All[^1]).IsEqualTo(new RetirePictureV1(_first.Value, LogoKeeper.Use, 2));
        await Assert.That(Shown()!.SmallUrl).IsEqualTo(At(_second, 128));
    }

    [Test]
    public async Task TwoInARow_TheLastOneWins_WhateverArrivesFirst()
    {
        Choose(_first);
        Choose(_second);
        await ShowAsync(_second, 2);
        await ShowAsync(_first, 1);
        await RefuseAsync(_first, 1, LogoRefusal.Failed);

        await Assert.That(Shown()!.PictureId).IsEqualTo(_second.Value);
        await Assert.That(Shown()!.State).IsEqualTo(LogoState.Ready);
        await Assert
            .That(
                _sent.All.SequenceEqual([
                    Used(_first, 1),
                    Used(_second, 2),
                    new RetirePictureV1(_first.Value, LogoKeeper.Use, 2),
                ])
            )
            .IsTrue();
    }

    /// <summary>The same picture, left and chosen again: only the answer to the last time counts.</summary>
    [Test]
    public async Task AnswerToAnOlderChoice_OfTheSamePicture_IsLate()
    {
        Choose(_first);
        Choose(_second);
        Choose(_first);

        await ShowAsync(_first, 1);
        var late = Shown()!.State;
        await ShowAsync(_first, 3);

        await Assert.That(late).IsEqualTo(LogoState.Preparing);
        await Assert.That(Shown()!.State).IsEqualTo(LogoState.Ready);
    }

    /// <summary>It was never left, so nobody prepares it again: if that failed, a logo that is seen would be deleted.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LogoThatIsSeen_ChosenAgain_IsReadyAtOnce_AndTheOtherIsLetGo(bool isRefused)
    {
        Choose(_first);
        await ShowAsync(_first, 1);
        Choose(_second);
        if (isRefused)
            await RefuseAsync(_second, 2, LogoRefusal.Failed);

        _sent.All.Clear();

        Choose(_first);
        await ShowAsync(_second, 2);

        await Assert
            .That(Shown())
            .IsEqualTo(new(_first.Value, LogoState.Ready, null, At(_first, 512), At(_first, 128)));
        await Assert.That(_sent.All.Single()).IsEqualTo(new RetirePictureV1(_second.Value, LogoKeeper.Use, 3));
    }

    [Test]
    public async Task LogoThatIsRefused_SaysWhy_LeavesTheOneBefore_AndMayBeChosenAgain()
    {
        Choose(_first);
        await ShowAsync(_first, 1);
        Choose(_second);
        await RefuseAsync(_second, 2, LogoRefusal.Failed);
        var refused = Shown();

        Choose(_second);

        await Assert
            .That(refused)
            .IsEqualTo(new(_second.Value, LogoState.Refused, LogoRefusal.Failed, At(_first, 512), At(_first, 128)));
        await Assert.That(Shown()!.State).IsEqualTo(LogoState.Preparing);
        await Assert.That(_sent.All[^1]).IsEqualTo(Used(_second, 3));
    }

    /// <summary>What was said to be refused does not come back by itself.</summary>
    [Test]
    public async Task LogoThatWasRefused_IsNotShown_ByTheSameChoice()
    {
        Choose(_first);
        await RefuseAsync(_first, 1, LogoRefusal.NotAPicture);
        await ShowAsync(_first, 1);

        await Assert.That(Shown()!.State).IsEqualTo(LogoState.Refused);
    }

    [Test]
    public async Task NoLogo_LetsGoTheOneThatIsSeen_AndTheOneThatIsPrepared()
    {
        Choose(_first);
        await ShowAsync(_first, 1);
        Choose(_second);
        _sent.All.Clear();

        Choose(null);
        await ShowAsync(_second, 2);

        await Assert.That(Shown()).IsNull();
        await Assert.That(_profile.LogoSmallUrl).IsNull();
        await Assert
            .That(
                _sent.All.SequenceEqual([
                    new RetirePictureV1(_first.Value, LogoKeeper.Use, 3),
                    new RetirePictureV1(_second.Value, LogoKeeper.Use, 3),
                ])
            )
            .IsTrue();
    }

    [Test]
    public async Task NoLogo_WhenThereIsNone_IsNoChange()
    {
        Choose(null);

        await Assert.That(_profile.DomainEvents).IsEmpty();
        await Assert.That(_sent.All).IsEmpty();
    }

    /// <summary>Media hides it, so its address would show nothing.</summary>
    [Test]
    public async Task LogoOfABusinessThatIsNotOpen_HasNoAddress()
    {
        Choose(_first);
        await ShowAsync(_first, 1);

        await Assert.That(Shown(isSuspended: true)).IsEqualTo(new(_first.Value, LogoState.Ready, null, null, null));
    }

    [Test]
    public async Task BusinessThatIsNotThere_IsNotFound()
    {
        _businesses.Profiles.Clear();

        var shown = await ShowAsync(_first, 1);
        var refused = await RefuseAsync(_first, 1, LogoRefusal.Failed);

        await Assert.That((shown, refused)).IsEqualTo((BusinessErrors.NotFoundCode, BusinessErrors.NotFoundCode));
    }

    private static Uri At(PictureId picture, int width) => new($"https://pictures.test/{picture.Value}/{width}.webp");

    private static UsePictureV1 Used(PictureId picture, long revision) =>
        new(picture.Value, LogoKeeper.Use, revision, WithInline: true);

    private void Choose(PictureId? picture)
    {
        var before = ChosenLogo.Of(_profile);
        BusinessBuilder.Must(_profile.Edit(new() { Logo = Change<PictureId>.To(picture) }, BusinessBuilder.Now));
        Keeper.Tell(_profile, before);
    }

    private async Task<string?> ShowAsync(PictureId picture, long revision)
    {
        ShowLogoHandler handler = new(_businesses, Keeper, _media);
        ReadyLogo logo = new(picture, At(picture, 512), At(picture, 128), Png);
        var shown = await handler.Handle(new(logo, new(revision)), CancellationToken.None);
        return shown.IsSuccess ? null : shown.Error.Code;
    }

    private async Task<string?> RefuseAsync(PictureId picture, long revision, LogoRefusal reason)
    {
        RefuseLogoHandler handler = new(_businesses, _media);
        var refused = await handler.Handle(new(picture, new(revision), reason), CancellationToken.None);
        return refused.IsSuccess ? null : refused.Error.Code;
    }

    private BusinessLogo? Shown(bool isSuspended = false)
    {
        FakeSurroundings around = new();
        return new BusinessPresenter(around, around)
            .Present(
                new(
                    new(null, null, isSuspended ? BusinessBuilder.Now : null, ArchivedAt: null, ErasedAt: null),
                    OwnerRole.Owner,
                    TransferOffer: null,
                    IsOfferedToThem: false,
                    _profile,
                    FakeBusinessTypes.Names
                )
            )
            .Profile.Logo;
    }
}
