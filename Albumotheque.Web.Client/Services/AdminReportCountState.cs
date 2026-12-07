namespace Albumotheque.Web.Client.Services;

public sealed class AdminReportCountState
{
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}
