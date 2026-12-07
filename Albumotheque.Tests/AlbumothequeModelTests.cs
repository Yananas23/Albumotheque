using Albumotheque.Core.Entities;
using Albumotheque.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Albumotheque.Tests;

public sealed class AlbumothequeModelTests
{
    [Fact]
    public void ModelContainsCatalogSeedAndPersonalUniquenessConstraints()
    {
        var options = new DbContextOptionsBuilder<AlbumothequeDbContext>()
            .UseSqlServer("Server=localhost;Database=Albumotheque;Integrated Security=True;TrustServerCertificate=True")
            .Options;

        using var context = new AlbumothequeDbContext(options);
        var model = context.GetService<IDesignTimeModel>().Model;

        Assert.Equal(15, GetSeedCount<Album>(model));
        Assert.Equal(8, GetSeedCount<Artist>(model));
        Assert.Equal(6, GetSeedCount<Genre>(model));
        Assert.Equal(3, GetSeedCount<FeaturedAlbum>(model));

        AssertUniqueIndex<Favorite>(model, nameof(Favorite.UserId), nameof(Favorite.AlbumId));
        AssertUniqueIndex<Rating>(model, nameof(Rating.UserId), nameof(Rating.AlbumId));
        AssertUniqueIndex<FeaturedAlbum>(model, nameof(FeaturedAlbum.AlbumId));
        AssertUniqueIndex<Artist>(model, nameof(Artist.MusicBrainzId));
        AssertUniqueIndex<Album>(model, nameof(Album.MusicBrainzId));
        AssertUniqueIndex<AlbumTrack>(
            model,
            nameof(AlbumTrack.AlbumId),
            nameof(AlbumTrack.DiscNumber),
            nameof(AlbumTrack.Position));
    }

    [Fact]
    public void SuggestionStatusDefaultsToPending()
    {
        var suggestion = new AlbumSuggestion
        {
            UserId = "keycloak-user",
            Title = "Nouvel album",
            ArtistName = "Artiste",
            CoverUrl = "/images/covers/album-cover.svg"
        };

        Assert.Equal(AlbumSuggestionStatus.Pending, suggestion.Status);
    }

    private static int GetSeedCount<TEntity>(IModel model) =>
        model.FindEntityType(typeof(TEntity))!.GetSeedData().Count();

    private static void AssertUniqueIndex<TEntity>(IModel model, params string[] propertyNames)
    {
        var index = model.FindEntityType(typeof(TEntity))!.GetIndexes()
            .Single(candidate => candidate.Properties
                .Select(property => property.Name)
                .SequenceEqual(propertyNames));

        Assert.True(index.IsUnique);
    }
}
