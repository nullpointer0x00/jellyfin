using System;
using Emby.Server.Implementations.Data;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Server.Implementations.Item;
using MediaBrowser.Controller.Entities;
using Xunit;
using ItemSortBy = Jellyfin.Data.Enums.ItemSortBy;

namespace Jellyfin.Server.Implementations.Tests.Item;

/// <summary>
/// Covers <see cref="InternalItemsQuery.CollapseResumableBySeries"/> on resume queries.
/// </summary>
public sealed class BaseItemRepositoryResumeBySeriesTests : SqliteDbTestFixture
{
    private const string MovieType = "MediaBrowser.Controller.Entities.Movies.Movie";
    private const string EpisodeType = "MediaBrowser.Controller.Entities.TV.Episode";

    private static readonly DateTime _now = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly BaseItemRepository _repository;
    private readonly User _user = new("test", "auth-provider", "reset-provider");

    private readonly Guid _olderEpisode = Guid.NewGuid();
    private readonly Guid _latestEpisode = Guid.NewGuid();
    private readonly Guid _otherSeriesEpisode = Guid.NewGuid();
    private readonly Guid _firstMovie = Guid.NewGuid();
    private readonly Guid _secondMovie = Guid.NewGuid();

    public BaseItemRepositoryResumeBySeriesTests()
    {
        using (var context = CreateDbContext())
        {
            Seed(context);
        }

        _repository = CreateBaseItemRepository(new ItemTypeLookup());
    }

    /// <summary>Without the flag every in-progress episode is listed, which is the existing behavior.</summary>
    [Fact]
    public void Resume_ListsEveryInProgressEpisodeByDefault()
    {
        var resumable = _repository.GetItemIdsList(new InternalItemsQuery(_user) { IsResumable = true });

        Assert.Equal(5, resumable.Count);
    }

    /// <summary>With the flag a series keeps only its latest-played episode, while movies are left alone.</summary>
    [Fact]
    public void Resume_CollapsedBySeries_KeepsLatestEpisodePerSeriesAndAllMovies()
    {
        var resumable = _repository.GetItemIdsList(new InternalItemsQuery(_user)
        {
            IsResumable = true,
            CollapseResumableBySeries = true,
            OrderBy = [(ItemSortBy.DatePlayed, SortOrder.Descending)]
        });

        Assert.Equal(new[] { _latestEpisode, _secondMovie, _otherSeriesEpisode, _firstMovie }, resumable);
    }

    private void Seed(JellyfinDbContext context)
    {
        context.Users.Add(_user);

        AddInProgress(context, _olderEpisode, EpisodeType, "series-a", _now.AddDays(-1));
        AddInProgress(context, _latestEpisode, EpisodeType, "series-a", _now);
        AddInProgress(context, _otherSeriesEpisode, EpisodeType, "series-b", _now.AddDays(-3));
        AddInProgress(context, _firstMovie, MovieType, null, _now.AddDays(-4));
        AddInProgress(context, _secondMovie, MovieType, null, _now.AddDays(-2));

        context.SaveChanges();
    }

    private void AddInProgress(JellyfinDbContext context, Guid id, string type, string? seriesKey, DateTime lastPlayed)
    {
        context.BaseItems.Add(new BaseItemEntity
        {
            Id = id,
            Type = type,
            Name = id.ToString("N"),
            SortName = id.ToString("N"),
            PresentationUniqueKey = id.ToString("N"),
            SeriesPresentationUniqueKey = seriesKey
        });

        context.UserData.Add(new UserData
        {
            ItemId = id,
            UserId = _user.Id,
            CustomDataKey = id.ToString("N"),
            PlaybackPositionTicks = 1000,
            LastPlayedDate = lastPlayed,
            Item = null!,
            User = null!
        });
    }
}
