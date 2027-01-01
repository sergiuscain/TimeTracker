using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using TimeTracker.Api.Contracts;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/settings")]
public sealed class SettingsController : ControllerBase
{
    private static readonly HashSet<string> Themes =
        ["classic", "slate", "graphite", "aurora", "amethyst"];

    private const string MinimizeToTray = "minimizeToTray";
    private const string Exit = "exit";

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(ToResponse(ReadConfig()));
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        [FromBody] UpdateAppSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConnectionString))
            return BadRequest(new { error = "Укажите строку подключения к базе данных." });

        if (!Themes.Contains(request.Theme))
            return BadRequest(new { error = "Выбрана неизвестная тема оформления." });

        if (request.CloseBehavior is not null &&
            request.CloseBehavior is not MinimizeToTray and not Exit)
        {
            return BadRequest(new { error = "Выбран неизвестный вариант закрытия приложения." });
        }

        string configPath = ConfigHelper.GetConfigPath();
        JsonObject config = ReadConfig();
        JsonObject connectionStrings = GetOrCreateSection(config, "ConnectionStrings");
        JsonObject timeTracker = GetOrCreateSection(config, "TimeTracker");
        JsonObject application = GetOrCreateSection(config, "Application");

        connectionStrings["Default"] = request.ConnectionString.Trim();
        timeTracker["GracePeriodSeconds"] = request.GracePeriodSeconds;
        timeTracker["MinActiveSessionDurationSeconds"] = request.MinActiveSessionDurationSeconds;
        timeTracker["BrowserFallback"] = request.BrowserFallback;
        timeTracker["JournalUntrackedDomains"] = request.JournalUntrackedDomains;
        application["LaunchAtStartup"] = request.LaunchAtStartup;
        application["Theme"] = request.Theme;
        application["CloseBehavior"] = request.CloseBehavior;

        string temporaryPath = $"{configPath}.{Guid.NewGuid():N}.tmp";
        await System.IO.File.WriteAllTextAsync(
            temporaryPath,
            config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
        System.IO.File.Move(temporaryPath, configPath, overwrite: true);

        return Ok(ToResponse(config));
    }

    internal static AppSettingsResponse Current() => ToResponse(ReadConfig());

    private static JsonObject ReadConfig()
    {
        return JsonNode.Parse(System.IO.File.ReadAllText(ConfigHelper.GetConfigPath()))?.AsObject()
            ?? throw new InvalidDataException("The TimeTracker config must contain a JSON object.");
    }

    private static JsonObject GetOrCreateSection(JsonObject config, string name)
    {
        if (config[name] is JsonObject section)
            return section;

        if (config[name] is not null)
            throw new InvalidDataException($"The {name} config section must be a JSON object.");

        section = new JsonObject();
        config[name] = section;
        return section;
    }

    private static AppSettingsResponse ToResponse(JsonObject config)
    {
        JsonObject connectionStrings = GetOrCreateSection(config, "ConnectionStrings");
        JsonObject timeTracker = GetOrCreateSection(config, "TimeTracker");
        JsonObject application = GetOrCreateSection(config, "Application");
        string? closeBehavior = GetNullableString(application["CloseBehavior"]);

        return new AppSettingsResponse(
            GetString(connectionStrings["Default"], "Data Source=timetracker.db"),
            GetInt(timeTracker["GracePeriodSeconds"], 30),
            GetInt(timeTracker["MinActiveSessionDurationSeconds"], 10),
            GetBool(application["LaunchAtStartup"], false),
            GetNullableString(application["Theme"]),
            closeBehavior is MinimizeToTray or Exit ? closeBehavior : null,
            GetBool(timeTracker["BrowserFallback"], false),
            GetBool(timeTracker["JournalUntrackedDomains"], false));
    }

    private static string GetString(JsonNode? value, string fallback) =>
        GetNullableString(value) ?? fallback;

    private static string? GetNullableString(JsonNode? value) =>
        value is JsonValue jsonValue && jsonValue.TryGetValue(out string? result)
            ? result
            : null;

    private static int GetInt(JsonNode? value, int fallback) =>
        value is JsonValue jsonValue && jsonValue.TryGetValue(out int result)
            ? result
            : fallback;

    private static bool GetBool(JsonNode? value, bool fallback) =>
        value is JsonValue jsonValue && jsonValue.TryGetValue(out bool result)
            ? result
            : fallback;
}
