using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Muse.Api.Controllers;
using Muse.Api.Models;
using Muse.Api.Services;

namespace Muse.Api.Tests.Controllers;

public class AppControllerTests
{
    private static AppController CreateController(
        Mock<ISpotifyService>? spotifyMock = null,
        Mock<IMusicBrainzService>? musicBrainzMock = null,
        Mock<IMusicPersistenceService>? persistenceMock = null,
        Guid? userId = null)
    {
        var controller = new AppController(
            (spotifyMock ?? new Mock<ISpotifyService>()).Object,
            (musicBrainzMock ?? new Mock<IMusicBrainzService>()).Object,
            (persistenceMock ?? new Mock<IMusicPersistenceService>()).Object);

        var claims = new List<Claim>();
        if (userId is not null)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims))
            }
        };

        return controller;
    }

    [Fact]
    public void Get_ReturnsHelloWorld()
    {
        var controller = CreateController();

        var result = controller.Get();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal("Hello World", okResult.Value);
    }

    [Fact]
    public async Task GetSongsForMovie_ReturnsNotFound_WhenNoSoundtrackFound()
    {
        var musicBrainzMock = new Mock<IMusicBrainzService>();
        musicBrainzMock.Setup(m => m.GetSoundtrackAsync("Unknown Movie"))
            .ReturnsAsync(((string AlbumTitle, List<SongInfo> Songs)?)null);

        var controller = CreateController(musicBrainzMock: musicBrainzMock);

        var result = await controller.GetSongsForMovie("Unknown Movie");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetSongsForMovie_ReturnsOkWithAlbumAndSongs_WhenSoundtrackFound()
    {
        var songs = new List<SongInfo> { new("Song A", "Artist A", new List<string> { "Rock" }) };
        var musicBrainzMock = new Mock<IMusicBrainzService>();
        musicBrainzMock.Setup(m => m.GetSoundtrackAsync("Inception"))
            .ReturnsAsync(("Inception Soundtrack", songs));

        var controller = CreateController(musicBrainzMock: musicBrainzMock);

        var result = await controller.GetSongsForMovie("Inception");

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task SaveSongsForMovie_ReturnsNotFound_WhenNoSoundtrackFound()
    {
        var musicBrainzMock = new Mock<IMusicBrainzService>();
        musicBrainzMock.Setup(m => m.GetSoundtrackAsync(It.IsAny<string>()))
            .ReturnsAsync(((string AlbumTitle, List<SongInfo> Songs)?)null);

        var controller = CreateController(musicBrainzMock: musicBrainzMock, userId: Guid.NewGuid());

        var result = await controller.SaveSongsForMovie("Unknown Movie");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task SaveSongsForMovie_SavesPlaylist_AndReturnsOk_WhenSoundtrackFound()
    {
        var songs = new List<SongInfo> { new("Song A", "Artist A", new List<string>()) };
        var userId = Guid.NewGuid();
        var playlist = new Playlist { Id = Guid.NewGuid(), Name = "Inception Soundtrack" };

        var musicBrainzMock = new Mock<IMusicBrainzService>();
        musicBrainzMock.Setup(m => m.GetSoundtrackAsync("Inception"))
            .ReturnsAsync(("Inception Soundtrack", songs));

        var persistenceMock = new Mock<IMusicPersistenceService>();
        persistenceMock
            .Setup(p => p.SaveSoundtrackAsync("Inception", "Inception Soundtrack", songs, userId))
            .ReturnsAsync(playlist);

        var controller = CreateController(musicBrainzMock: musicBrainzMock, persistenceMock: persistenceMock, userId: userId);

        var result = await controller.SaveSongsForMovie("Inception");

        Assert.IsType<OkObjectResult>(result);
        persistenceMock.Verify(
            p => p.SaveSoundtrackAsync("Inception", "Inception Soundtrack", songs, userId), Times.Once);
    }
}
