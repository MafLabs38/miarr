namespace Miarr.Bots;

public enum ConnectionState
{
    Stopped,
    Connecting,
    CodeRequired,
    PasswordRequired,
    Connected,
    Error,
}
