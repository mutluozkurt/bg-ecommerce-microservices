using System.Net.Http.Json;
using Shared.Messaging;
using Shared.Web;

namespace IntegrationWorker;

public static class HttpClientExtensions
{
    // Correlation id'yi header olarak taşır, böylece çağrılan servisin logları da aynı id ile yazılır.
    // Başarısız cevapta hata fırlatır; mesajın tekrar denenip denenmeyeceğine temel sınıf karar verir.
    public static async Task PostWithCorrelationIdAsync(
        this HttpClient client, string url, object body, Guid correlationId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationId.ToString());

        using var response = await client.SendAsync(request, cancellationToken);

        // 400 gibi hatalar tekrar denense de düzelmez. 408 ve 429 ise geçicidir.
        if ((int)response.StatusCode is >= 400 and < 500 and not 408 and not 429)
            throw new PermanentMessageException($"{url} returned {(int)response.StatusCode}.");

        response.EnsureSuccessStatusCode();
    }
}
