
using FileTray.Models;
using FileTray.Services;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FileTray.Tests;

public class PersistenceServiceTests
{
    [Fact]
    public async Task LoadAsync_FileNotExists_ReturnsEmptyList()
    {
        var settings = Options.Create(new AppSettings
        {
            Persistence = new PersistenceSettings
            {
                FilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "test.json")
            }
        });

        var service = new PersistenceService(settings, Microsoft.Extensions.Logging.Abstractions.NullLogger<PersistenceService>.Instance);
        var result = await service.LoadAsync();

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAndLoadAsync_RoundTrip_PreservesData()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var settings = Options.Create(new AppSettings
        {
            Persistence = new PersistenceSettings { FilePath = Path.Combine(tempPath, "test.json") }
        });

        var service = new PersistenceService(settings, Microsoft.Extensions.Logging.Abstractions.NullLogger<PersistenceService>.Instance);
        var items = new List<TrayItem>
        {
            new() { Id = "1", OriginalPath = "C:\\test\\file.txt", DisplayName = "file.txt", ItemType = TrayItemType.File },
            new() { Id = "2", OriginalPath = "C:\\test\\folder", DisplayName = "folder", ItemType = TrayItemType.Directory }
        };

        await service.SaveAsync(items);
        var loaded = await service.LoadAsync();

        loaded.Should().HaveCount(2);
        loaded[0].Id.Should().Be("1");
        loaded[0].OriginalPath.Should().Be("C:\\test\\file.txt");
        loaded[1].ItemType.Should().Be(TrayItemType.Directory);
    }

    [Fact]
    public async Task LoadAsync_CorruptedFile_ReturnsEmptyList()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempPath);
        var filePath = Path.Combine(tempPath, "test.json");
        await File.WriteAllTextAsync(filePath, "{ invalid json }");

        var settings = Options.Create(new AppSettings { Persistence = new PersistenceSettings { FilePath = filePath } });
        var service = new PersistenceService(settings, Microsoft.Extensions.Logging.Abstractions.NullLogger<PersistenceService>.Instance);

        var result = await service.LoadAsync();

        result.Should().BeEmpty();
    }
}
