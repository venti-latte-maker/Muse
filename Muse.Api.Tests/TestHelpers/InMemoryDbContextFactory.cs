using Microsoft.EntityFrameworkCore;
using Muse.Api.Data;

namespace Muse.Api.Tests.TestHelpers;

public static class InMemoryDbContextFactory
{
    public static MuseDbContext Create()
    {
        var options = new DbContextOptionsBuilder<MuseDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new MuseDbContext(options);
    }
}
