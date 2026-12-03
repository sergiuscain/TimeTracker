using System.Text.Json.Serialization;

namespace TimeTracker.Core.Entities;

public class GroupTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }

    [JsonIgnore]
    public Group? Group { get; set; }

    /// <summary>Имя процесса в нижнем регистре, например "code", "docker".</summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>Человекочитаемое имя, например "VS Code".</summary>
    public string DisplayName { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
}