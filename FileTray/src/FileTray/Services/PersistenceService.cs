
using FileTray.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.IO;
using System.Text.Json;

namespace FileTray.Services;

public class PersistenceService : IPersistenceService
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    private readonly ILogger<PersistenceService> _logger;

    public PersistenceService(IOptions<AppSettings> settings, ILogger<PersistenceService> logger)
    {
        var path = settings.Value.Persistence.FilePath;
        _filePath = Environment.ExpandEnvironmentVariables(path);
        _logger = logger;
    }

    public async Task<List<TrayItem>> LoadAsync()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new List<TrayItem>();
            }

            var json = await File.ReadAllTextAsync(_filePath);
            return JsonSerializer.Deserialize<List<TrayItem>>(json, _jsonOptions) ?? new List<TrayItem>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load persistence data from {FilePath}", _filePath);
            return new List<TrayItem>();
        }
    }

    public async Task SaveAsync(List<TrayItem> items)
    {
        try
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(items, _jsonOptions);
            await File.WriteAllTextAsync(_filePath, json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save persistence data to {FilePath}", _filePath);
        }
    }
}
