namespace Habits.Web.Services;

public sealed class Notifier
{
    public string? Message { get; private set; }

    public event Action? Changed;

    public void Success(string message)
    {
        Message = message;
        Changed?.Invoke();
    }

    public void Clear()
    {
        Message = null;
        Changed?.Invoke();
    }
}
