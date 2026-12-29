namespace Feeder.Application.Commands;

/// <summary>
/// The Commands Function did not accept the tare request.
/// </summary>
public sealed class CommandsTareException : Exception
{
    public CommandsTareException(string message)
        : base(message)
    {
    }

    public CommandsTareException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
