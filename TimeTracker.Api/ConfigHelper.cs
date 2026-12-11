using System.Text.Json;
using System.Text.Json.Nodes;

namespace TimeTracker.Api;

public static class ConfigHelper
{
    public static string EnsureConfigExists()
    {
        string configPath = GetConfigPath();
        string appFolder = Path.GetDirectoryName(configPath)!;
        Directory.CreateDirectory(appFolder);

        if (!File.Exists(configPath))
        {
            string defaultConfig = """
            {
              "ConnectionStrings": {
                "Default": "Data Source=timetracker.db"
              },
              "TimeTracker": {
                "GracePeriodSeconds": 30,
                "MinActiveSessionDurationSeconds": 10
              },
              "Application": {
                "LaunchAtStartup": false,
                "Theme": null,
                "CloseBehavior": null
              }
            }
            """;

            File.WriteAllText(configPath, defaultConfig);
        }

        EnsureApplicationSettings(configPath);
        return configPath;
    }

    public static string GetConfigPath()
    {
        string? appDataPath = Environment.GetEnvironmentVariable("APPDATA");
        if (string.IsNullOrWhiteSpace(appDataPath))
            appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if (string.IsNullOrWhiteSpace(appDataPath))
            throw new InvalidOperationException("The application data directory is not available.");

        return Path.Combine(appDataPath, "TimeTracker", "config.json");
    }

    private static void EnsureApplicationSettings(string configPath)
    {
        JsonObject config = JsonNode.Parse(File.ReadAllText(configPath))?.AsObject()
            ?? throw new InvalidDataException("The TimeTracker config must contain a JSON object.");

        JsonObject application;
        if (config["Application"] is JsonObject existingApplication)
        {
            application = existingApplication;
        }
        else if (config["Application"] is null)
        {
            application = new JsonObject();
            config["Application"] = application;
        }
        else
        {
            throw new InvalidDataException("The Application config section must be a JSON object.");
        }

        bool changed = false;
        if (!application.ContainsKey("Theme"))
        {
            application["Theme"] = null;
            changed = true;
        }
        if (!application.ContainsKey("LaunchAtStartup"))
        {
            application["LaunchAtStartup"] = false;
            changed = true;
        }
        if (!application.ContainsKey("CloseBehavior"))
        {
            application["CloseBehavior"] = null;
            changed = true;
        }

        if (changed)
        {
            File.WriteAllText(
                configPath,
                config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}