using Microsoft.AspNetCore.Mvc;
using Moq;
using Muse.Api.Controllers;
using Muse.Api.Dtos;
using Muse.Api.Exceptions;
using Muse.Api.Services;

namespace Muse.Api.Tests.Controllers;

public class AuthControllerTests
{
    [Fact]
    public async Task SignUp_ReturnsOk_WithAuthServiceResult()
    {
        var authServiceMock = new Mock<IAuthService>();
        var request = new RegisterRequest("newuser", "newuser@example.com", "password123");
        var expected = new AuthResponse("token", DateTime.UtcNow.AddHours(2), "newuser", "newuser@example.com");
        authServiceMock.Setup(s => s.RegisterAsync(request)).ReturnsAsync(expected);

        var controller = new AuthController(authServiceMock.Object);

        var result = await controller.SignUp(request);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public async Task SignIn_ReturnsOk_WithAuthServiceResult()
    {
        var authServiceMock = new Mock<IAuthService>();
        var request = new LoginRequest("user@example.com", "password123");
        var expected = new AuthResponse("token", DateTime.UtcNow.AddHours(2), "user", "user@example.com");
        authServiceMock.Setup(s => s.LoginAsync(request)).ReturnsAsync(expected);

        var controller = new AuthController(authServiceMock.Object);

        var result = await controller.SignIn(request);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public async Task SignIn_PropagatesAuthException_WhenCredentialsInvalid()
    {
        var authServiceMock = new Mock<IAuthService>();
        var request = new LoginRequest("user@example.com", "wrongpassword");
        authServiceMock.Setup(s => s.LoginAsync(request))
            .ThrowsAsync(new AuthException("Invalid email or password.", 401));

        var controller = new AuthController(authServiceMock.Object);

        var ex = await Assert.ThrowsAsync<AuthException>(() => controller.SignIn(request));
        Assert.Equal(401, ex.StatusCode);
    }
}
