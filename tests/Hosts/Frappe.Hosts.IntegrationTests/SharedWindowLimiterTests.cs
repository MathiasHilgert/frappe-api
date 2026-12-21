using System.Threading.RateLimiting;
using Frappe.Hosting.Defaults.Internal.RateLimiting;
using Frappe.Platform.Caching;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>The framework drops the limiter of a caller that is idle, and what it counted on its own goes with it.</summary>
public sealed class SharedWindowLimiterTests
{
    [Test]
    public async Task WhatAReplicaCountedOnItsOwn_IsKept_WhileItStillCounts()
    {
        await using var limiter = new SharedWindowLimiter(
            new NoWindows(),
            "caller",
            [new SharedWindow(1, TimeSpan.FromMinutes(1), Slides: true)],
            () =>
                new FixedWindowRateLimiter(
                    new FixedWindowRateLimiterOptions { PermitLimit = 1, Window = TimeSpan.FromMinutes(1) }
                ),
            TimeProvider.System
        );

        using var first = await limiter.AcquireAsync();
        using var second = await limiter.AcquireAsync();

        await Assert.That(first.IsAcquired).IsTrue();
        await Assert.That(second.IsAcquired).IsFalse();
        await Assert.That(limiter.IdleDuration).IsNull();
    }
}
