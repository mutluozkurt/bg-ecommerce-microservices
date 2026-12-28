namespace NotificationApi.Senders;

// Kişisel bilgiler loga ve veritabanına maskelenerek yazılır.
public static class Mask
{
    // ali@example.com -> a***@example.com
    public static string Email(string email)
    {
        var at = email.IndexOf('@');
        return at < 1 ? "***" : $"{email[0]}***{email[at..]}";
    }

    // +905551112233 -> ***33
    public static string Phone(string phone) =>
        phone.Length < 2 ? "***" : $"***{phone[^2..]}";
}
