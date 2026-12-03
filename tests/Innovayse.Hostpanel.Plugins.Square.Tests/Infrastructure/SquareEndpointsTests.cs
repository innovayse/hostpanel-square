using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>The hosts of the two environments and the paths of the calls.</summary>
public sealed class SquareEndpointsTests
{
    /// <summary>The two modes use two different https hosts, and neither is the other's.</summary>
    [Fact]
    public void BaseAddress_DefinedModes_AreTwoSeparateHosts()
    {
        Assert.Equal("https://connect.squareupsandbox.com", SquareEndpoints.BaseAddress(SquareMode.Sandbox));
        Assert.Equal("https://connect.squareup.com", SquareEndpoints.BaseAddress(SquareMode.Production));
    }

    /// <summary>A mode that is not defined gets no host, so nothing is ever sent to a default.</summary>
    [Fact]
    public void BaseAddress_UndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareEndpoints.BaseAddress((SquareMode)0));
    }

    /// <summary>An id is escaped in every path, so it can never change the path.</summary>
    [Fact]
    public void Paths_IdWithSlashAndQuestionMark_IsEscaped()
    {
        Assert.Equal("/v2/orders/a%2Fb%3Fc", SquareEndpoints.Order("a/b?c"));
        Assert.Equal("/v2/payments/a%2Fb%3Fc", SquareEndpoints.Payment("a/b?c"));
        Assert.Equal("/v2/refunds/a%2Fb%3Fc", SquareEndpoints.Refund("a/b?c"));
        Assert.Equal("/v2/locations/a%2Fb%3Fc", SquareEndpoints.Location("a/b?c"));
    }

    /// <summary>The disputes path carries the escaped location and, after the first page, the escaped cursor.</summary>
    [Fact]
    public void DisputesOf_LocationAndCursor_AreEscapedInTheQuery()
    {
        Assert.Equal("/v2/disputes?location_id=a%26b", SquareEndpoints.DisputesOf("a&b", null));
        Assert.Equal("/v2/disputes?location_id=L1&cursor=c%3D%3D", SquareEndpoints.DisputesOf("L1", "c=="));
    }
}
