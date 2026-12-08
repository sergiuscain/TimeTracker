namespace TimeTracker.Api;

public static class ConfigHelper
{
    public static string EnsureConfigExists()
    {
        string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string appFolder = Path.Combine(appDataPath, "TimeTracker");
        Directory.CreateDirectory(appFolder);

        string configPath = Path.Combine(appFolder, "config.json");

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
              }
            }
            """;

            File.WriteAllText(configPath, defaultConfig);
        }

        return configPath;
    }
}