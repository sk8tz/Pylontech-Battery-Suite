namespace PylonUpdater.App;

public enum NotifyLevel { Info, Success, Warning, Danger }

/// <summary>A request to surface a toast/growl ("snack"). Raised by VMs, shown by the shell view.</summary>
public readonly record struct Notification(NotifyLevel Level, string Title, string Message);
