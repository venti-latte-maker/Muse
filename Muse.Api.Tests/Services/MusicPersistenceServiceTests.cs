using Microsoft.EntityFrameworkCore;
using Moq;
using Muse.Api.Data;
using Muse.Api.Models;
using Muse.Api.Services;
using Muse.Api.Tests.TestHelpers;

namespace Muse.Api.Tests.Services;

public class MusicPersistenceServiceTests
{
    private static (MusicPersistenceService Service, MuseDbContext Db, Mock<IYoutubeService> YoutubeMock, Mock<ITmdbService> TmdbMock)
        CreateService()
    {
        var db = InMemoryDbContextFactory.Create();
        var youtubeMock = new Mock<IYoutubeService>();
        var tmdbMock = new Mock<ITmdbService>();
        var service = new MusicPersistenceService(db, youtubeMock.Object, tmdbMock.Object);
        return (service, db, youtubeMock, tmdbMock);
    }

    [Fact]
    public async Task SaveSoundtrackAsync_CreatesMovieArtistsSongsAndGenres_WhenNoneExist()
    {
        var (service, db, youtubeMock, tmdbMock) = CreateService();

        tmdbMock.Setup(t => t.GetMovieMetadataAsync("Inception"))
            .ReturnsAsync(new MovieMetadata(2010, "poster.jpg", new List<string> { "Action", "Drama" }));
        youtubeMock.Setup(y => y.SearchVideoUrlAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync("https://youtube.com/watch?v=generated");

        var songs = new List<SongInfo>
        {
            new("Song A", "Artist A", new List<string> { "Action" }),
            new("Song B", "Artist B", new List<string> { "Drama", "Action" })
        };
        var creatorId = Guid.NewGuid();

        var playlist = await service.SaveSoundtrackAsync("Inception", "Inception Soundtrack", songs, creatorId);

        Assert.Equal("Inception Soundtrack", playlist.Name);
        Assert.True(playlist.isPublic);
        Assert.Equal("system", playlist.source);
        Assert.Equal(creatorId, playlist.CreatorId);

        var movie = Assert.Single(db.Movies.Include(m => m.Genres));
        Assert.Equal("Inception", movie.Title);
        Assert.Equal(2010, movie.Year);
        Assert.Equal(2, movie.Genres.Count);

        Assert.Equal(2, db.Artists.Count());
        Assert.Equal(2, db.Songs.Count());

        var playlistSongs = db.PlaylistSongs.OrderBy(ps => ps.Position).ToList();
        Assert.Equal(2, playlistSongs.Count);
        Assert.Equal(0, playlistSongs[0].Position);
        Assert.Equal(1, playlistSongs[1].Position);

        // "Action" is shared between both songs and should not be duplicated in the Genres table
        Assert.Single(db.Genres.Where(g => g.Name == "Action"));

        youtubeMock.Verify(y => y.SearchVideoUrlAsync("Song A", "Artist A"), Times.Once);
        youtubeMock.Verify(y => y.SearchVideoUrlAsync("Song B", "Artist B"), Times.Once);
        tmdbMock.Verify(t => t.GetMovieMetadataAsync("Inception"), Times.Once);
    }

    [Fact]
    public async Task SaveSoundtrackAsync_ReusesExistingMovie_AndDoesNotRefetchMetadata()
    {
        var (service, db, youtubeMock, tmdbMock) = CreateService();

        var existingMovie = new Movie { id = Guid.NewGuid(), Title = "Inception", Year = 2010, PosterUrl = "poster.jpg" };
        db.Movies.Add(existingMovie);
        await db.SaveChangesAsync();

        youtubeMock.Setup(y => y.SearchVideoUrlAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((string?)null);

        var songs = new List<SongInfo> { new("Song A", "Artist A", new List<string>()) };

        var playlist = await service.SaveSoundtrackAsync("Inception", "Inception Soundtrack", songs, null);

        Assert.Equal(existingMovie.id, playlist.MovieId);
        Assert.Single(db.Movies); // no duplicate movie created
        tmdbMock.Verify(t => t.GetMovieMetadataAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SaveSoundtrackAsync_ReusesExistingArtist_AcrossMultipleSongs()
    {
        var (service, db, youtubeMock, tmdbMock) = CreateService();

        tmdbMock.Setup(t => t.GetMovieMetadataAsync(It.IsAny<string>())).ReturnsAsync((MovieMetadata?)null);
        youtubeMock.Setup(y => y.SearchVideoUrlAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync((string?)null);

        var songs = new List<SongInfo>
        {
            new("Song A", "Shared Artist", new List<string>()),
            new("Song B", "Shared Artist", new List<string>())
        };

        await service.SaveSoundtrackAsync("Some Movie", "Album", songs, null);

        Assert.Single(db.Artists); // same artist reused, not duplicated
    }

    [Fact]
    public async Task SaveSoundtrackAsync_DoesNotOverwriteYoutubeUrl_WhenSongAlreadyHasOne()
    {
        var (service, db, youtubeMock, _) = CreateService();

        var movie = new Movie { id = Guid.NewGuid(), Title = "Existing Movie", Year = 2000, PosterUrl = "" };
        var artist = new Artist { Id = Guid.NewGuid(), Name = "Known Artist" };
        var song = new Song
        {
            Id = Guid.NewGuid(),
            Title = "Known Song",
            ArtistId = artist.Id,
            Artist = artist,
            MovieId = movie.id,
            Movie = movie,
            YoutubeUrl = "https://youtube.com/already-set"
        };
        db.Movies.Add(movie);
        db.Artists.Add(artist);
        db.Songs.Add(song);
        await db.SaveChangesAsync();

        var songs = new List<SongInfo> { new("Known Song", "Known Artist", new List<string>()) };

        await service.SaveSoundtrackAsync("Existing Movie", "Album", songs, null);

        var reloaded = await db.Songs.FirstAsync(s => s.Id == song.Id);
        Assert.Equal("https://youtube.com/already-set", reloaded.YoutubeUrl);
        youtubeMock.Verify(y => y.SearchVideoUrlAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        Assert.Single(db.Songs); // reused existing song, no duplicate
    }
}
