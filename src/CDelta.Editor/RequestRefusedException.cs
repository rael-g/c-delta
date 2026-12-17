namespace CDelta.Editor;

/// <summary>A request the server declines on purpose, with the reason the editor shows.</summary>
internal sealed class RequestRefusedException(string message) : Exception(message);
