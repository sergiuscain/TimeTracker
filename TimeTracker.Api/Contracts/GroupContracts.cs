namespace TimeTracker.Api.Contracts;

public record CreateGroupRequest(string Name, string Color);
public record UpdateGroupRequest(string Name, string Color);
public record AddTaskRequest(string ProcessName, string DisplayName);