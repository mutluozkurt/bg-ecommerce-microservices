namespace Shared.Messaging;

// Tekrar denemenin işe yaramayacağı hatalar için (geçersiz istek, bilinmeyen mesaj türü gibi).
// Mesaj beklemeden dead-letter kuyruğuna gider.
public class PermanentMessageException(string message) : Exception(message);
