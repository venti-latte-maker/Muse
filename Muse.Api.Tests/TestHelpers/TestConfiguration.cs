using Microsoft.Extensions.Configuration;

namespace Muse.Api.Tests.TestHelpers;

public static class TestConfiguration
{
    public const string JwtKey = "test-super-secret-signing-key-for-unit-tests-only";
    public const string JwtIssuer = "muse-tests";
    public const string JwtAudience = "muse-tests-audience";

    public static IConfiguration Create() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = JwtKey,
                ["Jwt:Issuer"] = JwtIssuer,
                ["Jwt:Audience"] = JwtAudience
            })
            .Build();
}
