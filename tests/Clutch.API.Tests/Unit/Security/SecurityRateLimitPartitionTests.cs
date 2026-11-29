using System.Net;
using Clutch.API.Api.Security;

namespace Clutch.API.Tests.Unit.Security;

public sealed class SecurityRateLimitPartitionTests
{
    [Fact]
    public void Ipv6_addresses_in_one_64_prefix_share_a_partition()
    {
        var first = SecurityRateLimits.PartitionKey(IPAddress.Parse("2001:db8:1:2::1"));
        var second = SecurityRateLimits.PartitionKey(IPAddress.Parse("2001:db8:1:2:ffff:eeee:dddd:cccc"));
        var otherPrefix = SecurityRateLimits.PartitionKey(IPAddress.Parse("2001:db8:1:3::1"));

        Assert.Equal(first, second);
        Assert.NotEqual(first, otherPrefix);
    }

    [Fact]
    public void Ipv4_addresses_and_their_mapped_form_are_one_source_and_no_address_is_shared()
    {
        Assert.Equal("192.0.2.7", SecurityRateLimits.PartitionKey(IPAddress.Parse("192.0.2.7")));
        Assert.Equal("192.0.2.7", SecurityRateLimits.PartitionKey(IPAddress.Parse("::ffff:192.0.2.7")));
        Assert.NotEqual(
            SecurityRateLimits.PartitionKey(IPAddress.Parse("192.0.2.7")),
            SecurityRateLimits.PartitionKey(IPAddress.Parse("192.0.2.8")));
        Assert.Equal("unknown", SecurityRateLimits.PartitionKey(null));
    }
}
