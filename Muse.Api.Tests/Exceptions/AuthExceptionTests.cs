using Muse.Api.Exceptions;

namespace Muse.Api.Tests.Exceptions;

public class AuthExceptionTests
{
    [Fact]
    public void Constructor_SetsMessageAndStatusCode()
    {
        var ex = new AuthException("Invalid email or password.", 401);

        Assert.Equal("Invalid email or password.", ex.Message);
        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public void AuthException_IsARegularException()
    {
        var ex = new AuthException("conflict", 409);

        Assert.IsAssignableFrom<Exception>(ex);
    }
}
