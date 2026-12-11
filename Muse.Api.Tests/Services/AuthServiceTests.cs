using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Muse.Api.Data;
using Muse.Api.Dtos;
using Muse.Api.Exceptions;
using Muse.Api.Models;
using Muse.Api.Services;
using Muse.Api.Tests.TestHelpers;

namespace Muse.Api.Tests.Services;

public class AuthServiceTests
{
    private static AuthService CreateService(out MuseDbContext db)
    {
        db = InMemoryDbContextFactory.Create();
        return new AuthService(db, TestConfiguration.Create());
    }

    [Fact]
    public async Task RegisterAsync_CreatesUser_WithHashedPasswordAndDefaultRole()
    {
        var service = CreateService(out var db);
        var request = new RegisterRequest("newuser", "newuser@example.com", "password123");

        var response = await service.RegisterAsync(request);

        var user = Assert.Single(db.Users);
        Assert.Equal("newuser", user.Username);
        Assert.Equal("newuser@example.com", user.Email);
        Assert.Equal("generalPublic", user.Role);
        Assert.NotEqual("password123", user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("password123", user.PasswordHash));

        Assert.Equal("newuser", response.Username);
        Assert.Equal("newuser@example.com", response.Email);
        Assert.False(string.IsNullOrWhiteSpace(response.Token));
    }

    [Fact]
    public async Task RegisterAsync_Throws409_WhenEmailAlreadyExists()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User { Id = Guid.NewGuid(), Username = "existing", Email = "dup@example.com", PasswordHash = "hash" });
        await db.SaveChangesAsync();

        var request = new RegisterRequest("different", "dup@example.com", "password123");

        var ex = await Assert.ThrowsAsync<AuthException>(() => service.RegisterAsync(request));
        Assert.Equal(409, ex.StatusCode);
        Assert.Single(db.Users); // no new user created
    }

    [Fact]
    public async Task RegisterAsync_Throws409_WhenUsernameAlreadyExists()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User { Id = Guid.NewGuid(), Username = "taken", Email = "a@example.com", PasswordHash = "hash" });
        await db.SaveChangesAsync();

        var request = new RegisterRequest("taken", "b@example.com", "password123");

        var ex = await Assert.ThrowsAsync<AuthException>(() => service.RegisterAsync(request));
        Assert.Equal(409, ex.StatusCode);
        Assert.Single(db.Users);
    }

    [Fact]
    public async Task LoginAsync_ReturnsToken_ForValidCredentials()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Username = "loginuser",
            Email = "login@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword"),
            Role = "generalPublic"
        });
        await db.SaveChangesAsync();

        var response = await service.LoginAsync(new LoginRequest("login@example.com", "correctpassword"));

        Assert.Equal("loginuser", response.Username);
        Assert.Equal("login@example.com", response.Email);
        Assert.True(response.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task LoginAsync_Throws401_WhenUserDoesNotExist()
    {
        var service = CreateService(out _);

        var ex = await Assert.ThrowsAsync<AuthException>(
            () => service.LoginAsync(new LoginRequest("nobody@example.com", "whatever")));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task LoginAsync_Throws401_WhenPasswordIsWrong()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Username = "loginuser",
            Email = "login2@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword")
        });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AuthException>(
            () => service.LoginAsync(new LoginRequest("login2@example.com", "wrongpassword")));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task LoginAsync_TokenContainsExpectedClaims()
    {
        var service = CreateService(out var db);
        var userId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = userId,
            Username = "claimsuser",
            Email = "claims@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("password123"),
            Role = "admin"
        });
        await db.SaveChangesAsync();

        var response = await service.LoginAsync(new LoginRequest("claims@example.com", "password123"));

        var handler = new JwtSecurityTokenHandler();
        var principal = handler.ValidateToken(response.Token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = TestConfiguration.JwtIssuer,
            ValidateAudience = true,
            ValidAudience = TestConfiguration.JwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestConfiguration.JwtKey))
        }, out _);

        // JwtSecurityTokenHandler remaps the "sub" claim to ClaimTypes.NameIdentifier on validation
        Assert.Equal(userId.ToString(), principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("claimsuser", principal.FindFirst(ClaimTypes.Name)?.Value);
        Assert.Equal("admin", principal.FindFirst(ClaimTypes.Role)?.Value);
    }
}
